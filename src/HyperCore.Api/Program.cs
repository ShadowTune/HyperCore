using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Show enum values as "Queued" rather than 0.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The password is kept out of the code and out of Git (user secrets or an environment variable).
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not set.");

// Dependency injection: classes ask for what they need; it is wired up here.
builder.Services.AddDbContextFactory<AppDbContext>(o => o.UseNpgsql(connectionString));
builder.Services.AddSingleton(new RetryOptions(
    TimeSpan.FromSeconds(builder.Configuration.GetValue("LeaseSeconds", 30)),
    builder.Configuration.GetValue("MaxAttempts", 3)));
builder.Services.AddSingleton<IScheduler>(builder.Configuration["Scheduler"] switch
{
    null or "fair" => new FairScheduler(),
    "fifo" => new FifoScheduler(),
    var other => throw new InvalidOperationException($"Unknown scheduler '{other}'. Use 'fair' or 'fifo'.")
});
builder.Services.AddSingleton<IJobStore, JobStore>();
builder.Services.AddSingleton<IAccountStore, AccountStore>();
builder.Services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme)
    .AddBearerToken(o =>
    {
        o.BearerTokenExpiration = TimeSpan.FromHours(8);
        // Browsers cannot set headers on WebSockets, so the hub alone reads the token from the query.
        o.Events.OnMessageReceived = context =>
        {
            if (context.Request.Path.StartsWithSegments("/hub")) context.Token = context.Request.Query["access_token"];
            return Task.CompletedTask;
        };
    });
builder.Services.AddSignalR();
builder.Services.AddSingleton<IJobNotifier, SignalRNotifier>();
builder.Services.AddAuthorization();
builder.Services.AddHyperCoreRateLimits();

// Shared secret that proves a request comes from one of our workers.
var workerKey = builder.Configuration["WorkerKey"];
if (workerKey is null || workerKey.Length < 16)
    throw new InvalidOperationException("Set 'WorkerKey' to a secret of at least 16 characters.");

var storageRoot = Path.GetFullPath(builder.Configuration["StoragePath"] ?? "../../storage",
    builder.Environment.ContentRootPath);
builder.Services.AddSingleton<IFileStorage>(new LocalFileStorage(storageRoot));
// Images are removed after a day by default. Set RetentionHours to 0 to keep them forever.
var retentionHours = builder.Configuration.GetValue("RetentionHours", 24.0);
if (retentionHours > 0)
    builder.Services.AddHostedService(services => ActivatorUtilities.CreateInstance<CleanupService>(
        services, TimeSpan.FromHours(retentionHours)));
// Large enough for a processed PNG coming back from a worker; uploads have their own lower limit.
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 100 * 1024 * 1024);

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

// The dashboard: plain files from wwwroot. The policy lets the page run only its own scripts.
app.Use((context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' blob:";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    return next();
});
app.UseDefaultFiles();
app.UseStaticFiles();

// Order matters: first find out who is calling, then check permission and limits.
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapJobEndpoints();
app.MapBatchEndpoints();
app.MapWorkerEndpoints(workerKey);
app.MapHub<DashboardHub>("/hub");

app.Run();
