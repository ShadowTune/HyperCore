// How long a worker may stay silent, and how often a job may be tried.
public record RetryOptions(TimeSpan Lease, int MaxAttempts)
{
    // Three heartbeats fit in one lease, so a single lost message does not cost the job.
    public int HeartbeatSeconds => Math.Max(1, (int)Lease.TotalSeconds / 3);

    public JobStatus StatusAfterFailure(int attempts) =>
        attempts < MaxAttempts ? JobStatus.Queued : JobStatus.Failed;
}
