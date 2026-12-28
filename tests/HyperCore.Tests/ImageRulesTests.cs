using Xunit;

public class ImageRulesTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    [Theory]
    [InlineData("grayscale")]
    [InlineData("edges")]
    public void Accepts_a_png_with_a_known_operation(string operation) =>
        Assert.Null(ImageRules.Validate(operation, Png));

    [Theory]
    [InlineData("delete_everything")]
    [InlineData("")]
    public void Rejects_unknown_operations(string operation) =>
        Assert.NotNull(ImageRules.Validate(operation, Png));

    [Fact]
    public void Rejects_a_file_that_is_not_an_image() =>
        Assert.NotNull(ImageRules.Validate("blur", "<script>"u8));
}
