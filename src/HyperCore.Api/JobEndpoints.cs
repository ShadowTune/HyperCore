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
        app.MapPost("/jobs", async (IFormFile image, [FromForm] string operation, IJobStore store, IFileStorage files) =>
        {
            var (data, error) = await Uploads.ReadAsync(image, operation);
            if (error is not null) return Results.BadRequest(new { error });
            // Backpressure: refuse new work when the queue is long.
            if (await store.CountQueuedAsync() >= Uploads.MaxQueuedJobs)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            var job = new Job(Guid.NewGuid(), operation, JobStatus.Queued, CreatedAt: DateTimeOffset.UtcNow);
            await files.SaveAsync(job.Id, "input", data);   // saved before workers can see the job
            await store.AddAsync([job]);
            return Results.Accepted($"/jobs/{job.Id}", job);
        }).DisableAntiforgery();   // no cookies are used, so cross-site request forgery does not apply yet

        app.MapGet("/jobs/{id:guid}", async (Guid id, IJobStore store) =>
            await store.FindAsync(id) is { } job ? Results.Ok(job) : Results.NotFound());

        app.MapGet("/jobs/{id:guid}/result", async (Guid id, IJobStore store, IFileStorage files) =>
            await store.FindAsync(id) is { Status: JobStatus.Succeeded } && files.Open(id, "result.png") is { } stream
                ? Results.Stream(stream, "image/png", $"{id}.png")
                : Results.NotFound());
    }
}
