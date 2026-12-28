using System.IO.Compression;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

public static class BatchEndpoints
{
    private const int MaxImages = 20;
    // Below the server's 100 MB request limit, with room for the form itself.
    private const long MaxTotalBytes = 80 * 1024 * 1024;

    public static void MapBatchEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/batches").RequireAuthorization();

        api.MapPost("", async (IFormFileCollection images, [FromForm] string operation, ClaimsPrincipal user,
            IJobStore store, IFileStorage files) =>
        {
            if (images.Count is 0 or > MaxImages)
                return Results.BadRequest(new { error = $"send between 1 and {MaxImages} images" });

            if (images.Sum(i => i.Length) > MaxTotalBytes)
                return Results.BadRequest(new { error = "a batch can be at most 80 MB in total" });

            // Validate everything first, so a batch is accepted completely or not at all.
            var contents = new List<byte[]>();
            foreach (var image in images)
            {
                var (data, error) = await Uploads.ReadAsync(image, operation);
                if (error is not null) return Results.BadRequest(new { error, image = contents.Count + 1 });
                contents.Add(data);
            }
            if (await store.CountQueuedAsync() + contents.Count > Uploads.MaxQueuedJobs)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            var batchId = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow;
            var jobs = contents.Select((_, i) =>
                new Job(Guid.NewGuid(), operation, JobStatus.Queued, CreatedAt: now, BatchId: batchId, Position: i + 1,
                    OwnerId: user.UserId()))
                .ToList();
            for (var i = 0; i < jobs.Count; i++) await files.SaveAsync(jobs[i].Id, "input", contents[i]);
            await store.AddAsync(jobs);   // one transaction: all jobs appear together

            return Results.Accepted($"/batches/{batchId}", new { id = batchId, total = jobs.Count });
        })
        .RequireRateLimiting(RateLimits.Upload)
        .DisableAntiforgery();

        api.MapGet("", async (ClaimsPrincipal user, IJobStore store) =>
            (await store.FindRecentBatchJobsAsync(user.UserId()))
                .GroupBy(j => j.BatchId)
                .Select(g => new { id = g.Key, operation = g.First().Type, progress = BatchProgress.From(g.ToList()) })
                .Take(10));

        api.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, IJobStore store) =>
        {
            var jobs = await OwnedBatch(store, id, user);
            return jobs.Count == 0
                ? Results.NotFound()
                : Results.Ok(new { id, progress = BatchProgress.From(jobs), jobs });
        });

        api.MapGet("/{id:guid}/download", async (Guid id, ClaimsPrincipal user, IJobStore store, IFileStorage files) =>
        {
            var jobs = await OwnedBatch(store, id, user);
            if (jobs.Count == 0) return Results.NotFound();
            if (!BatchProgress.From(jobs).Finished) return Results.Conflict(new { error = "batch is still running" });

            // Built on disk rather than in memory; the file deletes itself after it is sent.
            var zipStream = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite,
                FileShare.None, 81920, FileOptions.DeleteOnClose);
            using (var zip = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var job in jobs.Where(j => j.Status == JobStatus.Succeeded))
                {
                    await using var source = files.Open(job.Id, "result.png");
                    if (source is null) continue;
                    // PNG is already compressed, so compressing again would only waste CPU.
                    await using var target = zip.CreateEntry($"{job.Position:D3}.png", CompressionLevel.NoCompression).Open();
                    await source.CopyToAsync(target);
                }
            }
            zipStream.Position = 0;
            return Results.File(zipStream, "application/zip", $"batch-{id}.zip");
        });
    }

    // Returns nothing for another user's batch.
    private static async Task<List<Job>> OwnedBatch(IJobStore store, Guid id, ClaimsPrincipal user) =>
        (await store.FindBatchAsync(id)).Where(j => j.OwnerId == user.UserId()).ToList();
}
