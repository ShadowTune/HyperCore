using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Show enum values as "Queued" rather than 0.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The password is kept out of the code and out of Git (user secrets or an environment variable).
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not set.");

// Dependency injection: classes ask for what they need; it is wired up here.
builder.Services.AddDbContextFactory<AppDbContext>(o => o.UseNpgsql(connectionString));
builder.Services.AddSingleton<IJobStore, JobStore>();

// Shared secret that proves a request comes from one of our workers.
var workerKey = builder.Configuration["WorkerKey"];
if (workerKey is null || workerKey.Length < 16)
    throw new InvalidOperationException("Set 'WorkerKey' to a secret of at least 16 characters.");

var app = builder.Build();

// Create or upgrade the tables. Handy in development; in production this is a separate deploy step.
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync())
    await db.Database.MigrateAsync();

// Healthy only if the database can be reached.
app.MapGet("/health", async (IDbContextFactory<AppDbContext> factory) =>
{
    await using var db = await factory.CreateDbContextAsync();
    return await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "ok" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapPost("/jobs", async (SubmitJob request, IJobStore store) =>
{
    if (JobRules.Validate(request) is { } error)
        return Results.BadRequest(new { error });
    // Backpressure: refuse new work when the queue is long.
    if (await store.CountQueuedAsync() >= 100)
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

    var job = new Job(Guid.NewGuid(), request.Type, request.Limit, JobStatus.Queued,
        CreatedAt: DateTimeOffset.UtcNow);
    await store.AddAsync(job);
    return Results.Accepted($"/jobs/{job.Id}", job);
});

app.MapWorkerEndpoints(workerKey);

app.MapGet("/jobs/{id:guid}", async (Guid id, IJobStore store) =>
    await store.FindAsync(id) is { } job ? Results.Ok(job) : Results.NotFound());

app.Run();
