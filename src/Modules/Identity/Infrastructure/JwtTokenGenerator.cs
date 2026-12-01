using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Nstech.Shared.Core.Security;
using Nstech.Modules.Identity.Application;

namespace Nstech.Modules.Identity.Infrastructure;

internal sealed record JwtSettings(string Issuer, string Audience, SymmetricSecurityKey Key, int ExpirationMinutes);

internal sealed class JwtTokenGenerator(
    JwtSettings settings, TimeProvider clock) : ITokenGenerator
{
    public TokenResponse Generate(UserIdentity identity)
    {
        var now = clock.GetUtcNow();
        var claims = new List<Claim>
        {
            new(AuthClaimTypes.Subject, identity.Id.ToString()),
            new(AuthClaimTypes.Name, identity.Username),
            new(AuthClaimTypes.Role, identity.Role),
            new(JwtAuthentication.SecurityStampClaim, identity.SecurityStamp.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };
        if (identity.CustomerId is { } customer)
            claims.Add(new Claim(AuthClaimTypes.CustomerId, customer.ToString()));

        var token = new JwtSecurityToken(settings.Issuer, settings.Audience, claims, now.UtcDateTime,
            now.AddMinutes(settings.ExpirationMinutes).UtcDateTime,
            new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256));
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", settings.ExpirationMinutes * 60);
    }
}
