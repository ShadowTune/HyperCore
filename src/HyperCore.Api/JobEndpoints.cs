using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

public static class Uploads
{
    public const int MaxQueuedJobs = 100;

    // Returns the file's bytes, or an error message.
    public static async Task<(byte[] Data, string? Error)> ReadAsync(IFormFile file, string operation)
    {
        // Check the size before reading the file into memory.
        if (file.Length > ImageRules.MaxUploadBytes) return ([], "image is larger than 10 MB");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        var data = buffer.ToArray();
        return (data, ImageRules.Validate(operation, data));
    }
}

public static class JobEndpoints
{
    public static void MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        // Every route in this group requires a valid token.
        var api = app.MapGroup("/jobs").RequireAuthorization();

        api.MapPost("", async (IFormFile image, [FromForm] string operation, ClaimsPrincipal user,
            IJobStore store, IFileStorage files) =>
        {
            var (data, error) = await Uploads.ReadAsync(image, operation);
            if (error is not null) return Results.BadRequest(new { error });
            // Backpressure: refuse new work when the queue is long.
            if (await store.CountQueuedAsync() >= Uploads.MaxQueuedJobs)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            var job = new Job(Guid.NewGuid(), operation, JobStatus.Queued, CreatedAt: DateTimeOffset.UtcNow,
                OwnerId: user.UserId());
            await files.SaveAsync(job.Id, "input", data);   // saved before workers can see the job
            await store.AddAsync([job]);
            return Results.Accepted($"/jobs/{job.Id}", job);
        })
        .RequireRateLimiting(RateLimits.Upload)
        .DisableAntiforgery();   // tokens are sent in a header, not cookies, so CSRF does not apply

        // Someone else's job looks exactly like a missing one, so ids cannot be probed.
        api.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, IJobStore store) =>
            await store.FindAsync(id) is { } job && job.OwnerId == user.UserId()
                ? Results.Ok(job) : Results.NotFound());

        api.MapGet("/{id:guid}/result", async (Guid id, ClaimsPrincipal user, IJobStore store, IFileStorage files) =>
            await store.FindAsync(id) is { Status: JobStatus.Succeeded } job && job.OwnerId == user.UserId()
                && files.Open(id, "result.png") is { } stream
                ? Results.Stream(stream, "image/png", $"{id}.png")
                : Results.NotFound());
    }
}
