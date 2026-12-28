// Deletes finished jobs and their images once they are old, so the disk does not fill up.
public class CleanupService(IJobStore store, IFileStorage files, TimeSpan retention, ILogger<CleanupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        var interval = retention < TimeSpan.FromMinutes(10) ? retention : TimeSpan.FromMinutes(10);
        using var timer = new PeriodicTimer(interval);
        do
        {
            try { await RunOnceAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Cleanup failed; it will be tried again");
            }
        } while (await timer.WaitForNextTickAsync(stopping));
    }

    private async Task RunOnceAsync(CancellationToken stopping)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;
        // In small groups, so one run never loads or locks too much.
        while (!stopping.IsCancellationRequested && await store.FindExpiredAsync(cutoff, 200) is { Count: > 0 } ids)
        {
            // Files first: if the program stops in between, the rows remain and are retried next time.
            foreach (var id in ids) files.Delete(id);
            await store.DeleteAsync(ids);
            logger.LogInformation("Removed {Count} old jobs", ids.Count);
        }
    }
}
