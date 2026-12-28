using Xunit;

public class BatchProgressTests
{
    private static Job With(JobStatus status) => new(Guid.NewGuid(), "blur", status);

    [Fact]
    public void Counts_jobs_and_is_not_finished_while_work_remains()
    {
        var p = BatchProgress.From([With(JobStatus.Succeeded), With(JobStatus.Failed),
            With(JobStatus.Running), With(JobStatus.Queued)]);

        Assert.Equal(4, p.Total);
        Assert.Equal(50, p.Percent);
        Assert.False(p.Finished);
    }

    [Fact]
    public void Is_finished_when_every_job_succeeded_or_failed() =>
        Assert.True(BatchProgress.From([With(JobStatus.Succeeded), With(JobStatus.Failed)]).Finished);
}
