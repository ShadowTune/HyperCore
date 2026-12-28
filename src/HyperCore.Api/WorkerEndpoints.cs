using System.Security.Cryptography;
using System.Text;

public static class WorkerKey
{
    // Constant-time comparison: the response time must not reveal how much of a guess was right.
    public static bool Matches(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}

public static class WorkerEndpoints
{
    public static void MapWorkerEndpoints(this IEndpointRouteBuilder app, string key)
    {
        // The filter protects every route in this group.
        var worker = app.MapGroup("/worker").AddEndpointFilter(async (context, next) =>
            WorkerKey.Matches(context.HttpContext.Request.Headers["X-Worker-Key"].ToString(), key)
                ? await next(context)
                : Results.Unauthorized());

        worker.MapPost("/next", async (IJobStore store) =>
            await store.ClaimNextAsync() is { } job
                ? Results.Ok(new { job.Id, operation = job.Type })
                : Results.NoContent());

        worker.MapGet("/jobs/{id:guid}/input", (Guid id, IFileStorage files) =>
            files.Open(id, "input") is { } stream
                ? Results.Stream(stream, "application/octet-stream")
                : Results.NotFound());

        worker.MapPost("/jobs/{id:guid}/result", async (Guid id, HttpRequest request, IJobStore store, IFileStorage files) =>
        {
            using var buffer = new MemoryStream();
            await request.Body.CopyToAsync(buffer);
            var png = buffer.ToArray();
            if (!ImageRules.IsPng(png)) return Results.BadRequest();
            if (await store.FindAsync(id) is not { Status: JobStatus.Running }) return Results.Conflict();

            await files.SaveAsync(id, "result.png", png);   // file first, then mark the job done
            return await store.FinishAsync(id, JobStatus.Succeeded, null) ? Results.NoContent() : Results.Conflict();
        });

        worker.MapPost("/jobs/{id:guid}/fail", async (Guid id, IJobStore store) =>
            await store.FinishAsync(id, JobStatus.Failed, "the image could not be processed")
                ? Results.NoContent() : Results.Conflict());
    }
}
