// A batch has no table of its own: its progress is calculated from its jobs,
// so the two can never disagree.
public record BatchProgress(int Total, int Queued, int Running, int Succeeded, int Failed)
{
    public int Percent => Total == 0 ? 0 : (Succeeded + Failed) * 100 / Total;
    public bool Finished => Total > 0 && Succeeded + Failed == Total;

    public static BatchProgress From(IReadOnlyCollection<Job> jobs) => new(
        jobs.Count,
        jobs.Count(j => j.Status == JobStatus.Queued),
        jobs.Count(j => j.Status == JobStatus.Running),
        jobs.Count(j => j.Status == JobStatus.Succeeded),
        jobs.Count(j => j.Status == JobStatus.Failed));
}
