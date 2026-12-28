using Xunit;

public class AccountRulesTests
{
    [Fact]
    public void Accepts_a_reasonable_username_and_password() =>
        Assert.Null(AccountRules.Validate("asha_01", "long-enough-password"));

    [Theory]
    [InlineData("ab", "long-enough-password")]
    [InlineData("has space", "long-enough-password")]
    [InlineData("asha", "short")]
    public void Rejects_weak_or_malformed_values(string username, string password) =>
        Assert.NotNull(AccountRules.Validate(username, password));
}
