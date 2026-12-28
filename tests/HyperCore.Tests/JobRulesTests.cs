using Xunit;

public class JobRulesTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(100_000_000)]
    public void Accepts_limits_on_the_boundaries(long limit) =>
        Assert.Null(JobRules.Validate(new SubmitJob("prime_count", limit)));

    [Theory]
    [InlineData("prime_count", 1)]
    [InlineData("prime_count", 100_000_001)]
    [InlineData("something_else", 10)]
    public void Rejects_bad_requests(string type, long limit) =>
        Assert.NotNull(JobRules.Validate(new SubmitJob(type, limit)));
}
