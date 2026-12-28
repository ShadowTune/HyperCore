using Microsoft.EntityFrameworkCore;

public record Account(Guid Id, string Username, string PasswordHash);

public static class AccountRules
{
    // Returns an error message, or null when the values are acceptable.
    public static string? Validate(string username, string password)
    {
        if (username.Length is < 3 or > 32 || !username.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            return "username must be 3-32 letters, digits or _";
        if (password.Length is < 10 or > 128)
            return "password must be 10-128 characters";
        return null;
    }
}

public interface IAccountStore
{
    Task<bool> TryAddAsync(Account account);
    Task<Account?> FindByNameAsync(string username);
}

public class AccountStore(IDbContextFactory<AppDbContext> factory) : IAccountStore
{
    public async Task<bool> TryAddAsync(Account account)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Accounts.Add(account);
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        // The unique index decides, so two simultaneous sign-ups cannot both get the name.
        catch (DbUpdateException)
        {
            if (await FindByNameAsync(account.Username) is null) throw;   // some other database problem
            return false;
        }
    }

    public async Task<Account?> FindByNameAsync(string username)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Username == username);
    }
}
