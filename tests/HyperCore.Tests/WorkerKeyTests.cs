using Xunit;

public class WorkerKeyTests
{
    [Theory]
    [InlineData("correct-key-123456", true)]
    [InlineData("wrong-key", false)]
    [InlineData("", false)]
    public void Only_the_exact_key_is_accepted(string provided, bool expected) =>
        Assert.Equal(expected, WorkerKey.Matches(provided, "correct-key-123456"));
}
