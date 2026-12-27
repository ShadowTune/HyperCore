using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Temporary storage: lives in memory, lost on restart. A database comes in a later step.
var jobs = new ConcurrentDictionary<Guid, Job>();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/jobs", (SubmitJob request) =>
{
    if (request.Type != "prime_count")
        return Results.BadRequest(new { error = "only 'prime_count' is supported for now" });
    if (request.Limit is < 2 or > 100_000_000)
        return Results.BadRequest(new { error = "limit must be between 2 and 100000000" });

    var job = new Job(Guid.NewGuid(), request.Type, request.Limit, "Queued");
    jobs[job.Id] = job;
    return Results.Created($"/jobs/{job.Id}", job);
});

app.MapGet("/jobs/{id:guid}", (Guid id) =>
    jobs.TryGetValue(id, out var job) ? Results.Ok(job) : Results.NotFound());

app.Run();

record SubmitJob(string Type, long Limit);
record Job(Guid Id, string Type, long Limit, string Status);
