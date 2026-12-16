using FitPlan.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace FitPlan.Api.Auth;

/// <summary>Hash delle password con PBKDF2 (PasswordHasher di ASP.NET Core Identity).</summary>
public class PasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
