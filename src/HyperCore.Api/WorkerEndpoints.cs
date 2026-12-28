using System.Security.Cryptography;
using System.Text;

public record WorkResult(long Count);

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
            await store.ClaimNextAsync() is { } job ? Results.Ok(new { job.Id, job.Limit }) : Results.NoContent());

        worker.MapPost("/jobs/{id:guid}/result", async (Guid id, WorkResult body, IJobStore store) =>
            body.Count >= 0 && await store.FinishAsync(id, JobStatus.Succeeded, body.Count, null)
                ? Results.NoContent() : Results.Conflict());

        worker.MapPost("/jobs/{id:guid}/fail", async (Guid id, IJobStore store) =>
            await store.FinishAsync(id, JobStatus.Failed, null, "the worker could not complete this job")
                ? Results.NoContent() : Results.Conflict());
    }
}
