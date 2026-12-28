// Upload rules in one place, separate from HTTP, so they can be tested directly.
public static class ImageRules
{
    public const long MaxUploadBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlySet<string> Operations =
        new HashSet<string> { "grayscale", "blur", "edges", "thumbnail" };

    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];

    // File names and content types come from the client and can lie, so check the first bytes.
    public static bool IsPng(ReadOnlySpan<byte> data) => data.StartsWith(Png);
    public static bool IsImage(ReadOnlySpan<byte> data) => IsPng(data) || data.StartsWith(Jpeg);

    // Returns an error message, or null when the upload is valid.
    public static string? Validate(string operation, ReadOnlySpan<byte> data)
    {
        if (!Operations.Contains(operation)) return "operation must be one of: " + string.Join(", ", Operations);
        if (data.Length > MaxUploadBytes) return "image is larger than 10 MB";
        if (!IsImage(data)) return "only PNG and JPEG images are accepted";
        return null;
    }
}
