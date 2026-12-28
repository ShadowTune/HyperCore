using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

// Browsers connect here to be told when something changes. Nothing is ever received from them.
[Authorize]
public class DashboardHub : Hub;

// Observer: worker endpoints announce a change without knowing how browsers are told.
public interface IJobNotifier
{
    Task ChangedAsync(Guid jobId);
}

public class SignalRNotifier(IHubContext<DashboardHub> hub, IJobStore store, ILogger<SignalRNotifier> logger)
    : IJobNotifier
{
    public async Task ChangedAsync(Guid jobId)
    {
        try
        {
            // Only the owner's browsers are told, and only which batch to reload.
            if (await store.FindAsync(jobId) is { BatchId: { } batchId } job)
                await hub.Clients.User(job.OwnerId.ToString()).SendAsync("batchChanged", batchId);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not notify the dashboard");   // never fail the worker's request
        }
    }
}
