// Input rules in one place, separate from HTTP, so they can be tested directly.
public static class JobRules
{
    public const long MinLimit = 2;
    public const long MaxLimit = 100_000_000;

    // Returns an error message, or null when the request is valid.
    public static string? Validate(SubmitJob request)
    {
        if (request.Type != "prime_count") return "only 'prime_count' is supported for now";
        if (request.Limit is < MinLimit or > MaxLimit) return $"limit must be between {MinLimit} and {MaxLimit}";
        return null;
    }
}
