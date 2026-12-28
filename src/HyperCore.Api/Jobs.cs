using Microsoft.EntityFrameworkCore;

public enum JobStatus { Queued, Running, Succeeded, Failed }

// Type is the image operation, for example "grayscale".
public record Job(Guid Id, string Type, JobStatus Status, string? Error = null,
    DateTimeOffset CreatedAt = default, DateTimeOffset? StartedAt = null,
    Guid? BatchId = null, int Position = 0);

public interface IJobStore
{
    Task AddAsync(IReadOnlyList<Job> jobs);
    Task<List<Job>> FindBatchAsync(Guid batchId);
    Task<Job?> FindAsync(Guid id);
    Task<int> CountQueuedAsync();
    Task<Job?> ClaimNextAsync();
    Task<bool> FinishAsync(Guid id, JobStatus status, string? error);
}

// The only class that talks to the database (Repository). The jobs table is also the queue.
public class JobStore(IDbContextFactory<AppDbContext> factory) : IJobStore
{
    // A job running longer than this is assumed abandoned by a dead worker and is handed out again.
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    public async Task AddAsync(IReadOnlyList<Job> jobs)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Jobs.AddRange(jobs);
        await db.SaveChangesAsync();   // EF wraps this in one transaction
    }

    public async Task<List<Job>> FindBatchAsync(Guid batchId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.AsNoTracking().Where(j => j.BatchId == batchId).OrderBy(j => j.Position).ToListAsync();
    }

    public async Task<Job?> FindAsync(Guid id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id);
    }

    public async Task<int> CountQueuedAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.CountAsync(j => j.Status == JobStatus.Queued);
    }

    public async Task<Job?> ClaimNextAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        while (true)
        {
            var now = DateTimeOffset.UtcNow;
            var expired = now - Lease;
            var claimable = db.Jobs.Where(j => j.Status == JobStatus.Queued ||
                                               (j.Status == JobStatus.Running && j.StartedAt < expired));

            var job = await claimable.OrderBy(j => j.CreatedAt).AsNoTracking().FirstOrDefaultAsync();
            if (job is null) return null;

            // One UPDATE with the same condition: if two workers race, only one changes the row.
            var changed = await claimable.Where(j => j.Id == job.Id).ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, JobStatus.Running)
                .SetProperty(j => j.StartedAt, now));
            if (changed == 1) return job with { Status = JobStatus.Running, StartedAt = now };
        }
    }

    // Only a running job can be finished, so a late duplicate report changes nothing.
    public async Task<bool> FinishAsync(Guid id, JobStatus status, string? error)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Jobs.Where(j => j.Id == id && j.Status == JobStatus.Running)
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, status)
                .SetProperty(j => j.Error, error)) == 1;
    }
}
