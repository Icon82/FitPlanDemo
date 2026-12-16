using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Services;

public class UserService(FitPlanDbContext db, PasswordService passwords)
{
    // Hash calcolato una volta: se l'email non esiste si verifica comunque una password,
    // così i tempi di risposta non rivelano quali utenti esistono.
    private static readonly Lazy<string> DummyHash = new(() => new PasswordService().Hash(new User(), "password-di-confronto"));

    public async Task<User?> AuthenticateAsync(string email, string password)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized);
        if (user is null)
        {
            passwords.Verify(new User { PasswordHash = DummyHash.Value }, password);
            return null;
        }
        return user.IsActive && passwords.Verify(user, password) ? user : null;
    }

    public Task<int?> ClientIdAsync(User user) => user.Role == UserRole.Client
        ? db.Clients.Where(c => c.UserId == user.Id).Select(c => (int?)c.Id).FirstOrDefaultAsync()
        : Task.FromResult<int?>(null);
}
