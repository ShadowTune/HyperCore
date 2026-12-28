using Xunit;

public class RetryRulesTests
{
    private static readonly RetryOptions Options = new(TimeSpan.FromSeconds(30), 3);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_failed_job_is_queued_again_while_attempts_remain(int attempts) =>
        Assert.Equal(JobStatus.Queued, Options.StatusAfterFailure(attempts));

    [Fact]
    public void The_last_failed_attempt_fails_the_job() =>
        Assert.Equal(JobStatus.Failed, Options.StatusAfterFailure(3));

    [Fact]
    public void Heartbeats_are_more_frequent_than_the_lease() =>
        Assert.Equal(10, Options.HeartbeatSeconds);
}
