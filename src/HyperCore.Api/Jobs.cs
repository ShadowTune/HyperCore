using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

public enum JobStatus { Queued, Running, Succeeded, Failed }

// Type is the image operation, for example "grayscale".
public record Job(Guid Id, string Type, JobStatus Status, string? Error = null,
    DateTimeOffset CreatedAt = default, DateTimeOffset? LeaseExpiresAt = null, int Attempts = 0,
    Guid? BatchId = null, int Position = 0, [property: JsonIgnore] Guid OwnerId = default,
    DateTimeOffset? StartedAt = null);

public interface IJobStore
{
    Task AddAsync(IReadOnlyList<Job> jobs);
    Task<List<Job>> FindBatchAsync(Guid batchId);
    Task<List<Job>> FindRecentBatchJobsAsync(Guid ownerId);
    Task<Job?> FindAsync(Guid id);
    Task<int> CountQueuedAsync();
    Task<Job?> ClaimNextAsync();
    Task<bool> RenewLeaseAsync(Guid id, int attempt);
    Task<bool> FinishAsync(Guid id, int attempt, JobStatus status, string? error);
    Task<List<Guid>> FindExpiredAsync(DateTimeOffset cutoff, int limit);
    Task DeleteAsync(IReadOnlyList<Guid> ids);
}

// The only class that talks to the database (Repository). The jobs table is also the queue.
public class JobStore(IDbContextFactory<AppDbContext> factory, RetryOptions retry, IScheduler scheduler)
    : IJobStore
{
    public async Task AddAsync(IReadOnlyList<Job> jobs)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Jobs.AddRange(jobs);
        await db.SaveChangesAsync();   // EF wraps this in one transaction
    }

    public async Task<Job?> FindAsync(Guid id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id);
    }

    public async Task<List<Job>> FindBatchAsync(Guid batchId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.AsNoTracking().Where(j => j.BatchId == batchId).OrderBy(j => j.Position).ToListAsync();
    }

    public async Task<List<Job>> FindRecentBatchJobsAsync(Guid ownerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.AsNoTracking().Where(j => j.OwnerId == ownerId && j.BatchId != null)
            .OrderByDescending(j => j.CreatedAt).Take(200).ToListAsync();
    }

    public async Task<int> CountQueuedAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.CountAsync(j => j.Status == JobStatus.Queued);
    }

    public async Task<Job?> ClaimNextAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var max = retry.MaxAttempts;

        // A job that keeps killing its workers must not be retried forever.
        var now = DateTimeOffset.UtcNow;
        await db.Jobs.Where(j => j.Status == JobStatus.Running && j.LeaseExpiresAt < now && j.Attempts >= max)
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, JobStatus.Failed)
                .SetProperty(j => j.Error, "no worker could finish this job"));

        while (true)
        {
            now = DateTimeOffset.UtcNow;
            var claimable = db.Jobs.Where(j => j.Status == JobStatus.Queued ||
                (j.Status == JobStatus.Running && j.LeaseExpiresAt < now && j.Attempts < max));

            // One row per user with waiting work; the scheduler chooses between them.
            var waiting = await claimable.GroupBy(j => j.OwnerId)
                .Select(g => new { OwnerId = g.Key, Oldest = g.Min(j => j.CreatedAt) })
                .ToListAsync();
            if (waiting.Count == 0) return null;

            var owners = waiting.Select(w => w.OwnerId).ToList();
            var running = await db.Jobs
                .Where(j => j.Status == JobStatus.Running && j.LeaseExpiresAt >= now && owners.Contains(j.OwnerId))
                .GroupBy(j => j.OwnerId)
                .Select(g => new { OwnerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(r => r.OwnerId, r => r.Count);
            var started = await db.Jobs.Where(j => owners.Contains(j.OwnerId))
                .GroupBy(j => j.OwnerId)
                .Select(g => new { OwnerId = g.Key, Last = g.Max(j => j.StartedAt) })
                .ToDictionaryAsync(r => r.OwnerId, r => r.Last);

            var owner = scheduler.PickOwner(waiting.Select(w => new OwnerQueue(w.OwnerId, w.Oldest,
                running.GetValueOrDefault(w.OwnerId), started.GetValueOrDefault(w.OwnerId))).ToList());
            var job = await claimable.Where(j => j.OwnerId == owner)
                .OrderBy(j => j.CreatedAt).ThenBy(j => j.Position).AsNoTracking().FirstOrDefaultAsync();
            if (job is null) continue;   // another worker took it in the meantime

            var attempt = job.Attempts + 1;
            var expires = now + retry.Lease;
            // One UPDATE with the same conditions: if two workers race, only one changes the row.
            var changed = await claimable.Where(j => j.Id == job.Id && j.Attempts == job.Attempts)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Status, JobStatus.Running)
                    .SetProperty(j => j.Attempts, attempt)
                    .SetProperty(j => j.LeaseExpiresAt, expires)
                    .SetProperty(j => j.StartedAt, now));
            if (changed == 1)
                return job with { Status = JobStatus.Running, Attempts = attempt, LeaseExpiresAt = expires, StartedAt = now };
        }
    }

    public async Task<bool> RenewLeaseAsync(Guid id, int attempt)
    {
        await using var db = await factory.CreateDbContextAsync();
        var expires = DateTimeOffset.UtcNow + retry.Lease;
        return await Owned(db, id, attempt)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.LeaseExpiresAt, expires)) == 1;
    }

    public async Task<bool> FinishAsync(Guid id, int attempt, JobStatus status, string? error)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await Owned(db, id, attempt).ExecuteUpdateAsync(s => s
            .SetProperty(j => j.Status, status)
            .SetProperty(j => j.Error, error)) == 1;
    }

    public async Task<List<Guid>> FindExpiredAsync(DateTimeOffset cutoff, int limit)
    {
        await using var db = await factory.CreateDbContextAsync();
        // A batch is kept whole while any of its jobs still has work to do.
        var unfinished = db.Jobs.Where(j => j.Status == JobStatus.Queued || j.Status == JobStatus.Running)
            .Select(j => j.BatchId);
        return await db.Jobs
            .Where(j => (j.Status == JobStatus.Succeeded || j.Status == JobStatus.Failed) && j.CreatedAt < cutoff
                && (j.BatchId == null || !unfinished.Contains(j.BatchId)))
            .OrderBy(j => j.CreatedAt).Select(j => j.Id).Take(limit).ToListAsync();
    }

    public async Task DeleteAsync(IReadOnlyList<Guid> ids)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Jobs.Where(j => ids.Contains(j.Id)).ExecuteDeleteAsync();
    }

    // The attempt number is a "fencing token": a worker that was presumed dead and comes back
    // holds an old number, so it cannot overwrite the work of its replacement.
    private static IQueryable<Job> Owned(AppDbContext db, Guid id, int attempt) =>
        db.Jobs.Where(j => j.Id == id && j.Attempts == attempt && j.Status == JobStatus.Running);
}
