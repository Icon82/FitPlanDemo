using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FitPlan.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FitPlan.Api.Auth;

public class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JwtOptions _opt = options.Value;

    public (string Token, DateTimeOffset ExpiresAt) Create(User user)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(_opt.ExpiresMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("name", user.FullName),
            new Claim("role", user.Role.ToString()),
        };
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_opt.Issuer, _opt.Audience, claims,
            notBefore: now.UtcDateTime, expires: expires.UtcDateTime, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

public static class Policies
{
    public const string Professional = "professional";
}

public static class ClaimsPrincipalExtensions
{
    public static int UserId(this ClaimsPrincipal p) =>
        int.Parse(p.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? throw new InvalidOperationException("sub mancante"));

    public static bool IsProfessional(this ClaimsPrincipal p) => p.IsInRole(nameof(UserRole.Professional));
}
