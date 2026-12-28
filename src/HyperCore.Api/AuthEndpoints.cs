using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;

public record Credentials(string? Username, string? Password);

public static class AuthEndpoints
{
    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").RequireRateLimiting(RateLimits.Login);

        auth.MapPost("/register", async (Credentials request, IAccountStore accounts, IPasswordHasher<Account> hasher) =>
        {
            var name = request.Username?.Trim().ToLowerInvariant() ?? "";
            var password = request.Password ?? "";
            if (AccountRules.Validate(name, password) is { } error)
                return Results.BadRequest(new { error });

            var account = new Account(Guid.NewGuid(), name, "");
            // Only a salted, deliberately slow hash is stored, never the password.
            account = account with { PasswordHash = hasher.HashPassword(account, password) };
            return await accounts.TryAddAsync(account)
                ? Results.Created()
                : Results.Conflict(new { error = "username is taken" });
        });

        // Used when the username does not exist, so both failures take about the same time.
        var nobody = new Account(Guid.Empty, "nobody", "");
        var decoyHash = new PasswordHasher<Account>().HashPassword(nobody, Guid.NewGuid().ToString());

        auth.MapPost("/login", async (Credentials request, IAccountStore accounts, IPasswordHasher<Account> hasher) =>
        {
            var account = await accounts.FindByNameAsync(request.Username?.Trim().ToLowerInvariant() ?? "");
            var result = hasher.VerifyHashedPassword(account ?? nobody, account?.PasswordHash ?? decoyHash,
                request.Password ?? "");
            if (account is null || result == PasswordVerificationResult.Failed)
                return Results.Unauthorized();   // never say which of the two was wrong

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()), new Claim(ClaimTypes.Name, account.Username)],
                BearerTokenDefaults.AuthenticationScheme);
            // Issues an encrypted, expiring access token.
            return Results.SignIn(new ClaimsPrincipal(identity),
                authenticationScheme: BearerTokenDefaults.AuthenticationScheme);
        });
    }
}
