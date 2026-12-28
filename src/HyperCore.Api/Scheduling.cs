// What the scheduler knows about one user who has jobs waiting.
public record OwnerQueue(Guid OwnerId, DateTimeOffset OldestWaiting, int Running, DateTimeOffset? LastStarted);

// Strategy: decides whose job runs next. The job store does not care which rule is in use.
public interface IScheduler
{
    Guid PickOwner(IReadOnlyList<OwnerQueue> queues);
}

// First come, first served. One large batch makes everyone behind it wait.
public class FifoScheduler : IScheduler
{
    public Guid PickOwner(IReadOnlyList<OwnerQueue> queues) => queues.MinBy(q => q.OldestWaiting)!.OwnerId;
}

// Users take turns: whoever has the fewest jobs running, then whoever was served longest ago.
public class FairScheduler : IScheduler
{
    public Guid PickOwner(IReadOnlyList<OwnerQueue> queues) => queues
        .OrderBy(q => q.Running)
        .ThenBy(q => q.LastStarted ?? DateTimeOffset.MinValue)
        .ThenBy(q => q.OldestWaiting)
        .First().OwnerId;
}
