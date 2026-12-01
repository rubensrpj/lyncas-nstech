using System.Security.Cryptography;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Nstech.Modules.Identity.Application;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Identity.Infrastructure;

internal static class JwtAuthentication
{
    internal const string SecurityStampClaim = "security_stamp";

    internal static void AddIdentityJwt(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var jwt = ReadSettings(configuration, environment);
        services.AddSingleton(jwt);
        services.AddScoped<ITokenGenerator, JwtTokenGenerator>();

        // https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.Events = new JwtBearerEvents { OnTokenValidated = ValidateAccountAsync };
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwt.Issuer,
                ValidateIssuer = true,
                ValidAudience = jwt.Audience,
                ValidateAudience = true,
                IssuerSigningKey = jwt.Key,
                ValidateIssuerSigningKey = true,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = AuthClaimTypes.Name,
                RoleClaimType = AuthClaimTypes.Role
            };
        });
        services.AddAuthorization();
    }

    private static async Task ValidateAccountAsync(TokenValidatedContext context)
    {
        var user = context.Principal;
        if (Guid.TryParse(user?.FindFirstValue(AuthClaimTypes.Subject), out var id) &&
            Guid.TryParse(user?.FindFirstValue(SecurityStampClaim), out var stamp))
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<IdentityDbContext>();
            if (await db.Users.AnyAsync(account => account.Id == id && account.SecurityStamp == stamp,
                    context.HttpContext.RequestAborted))
                return;
        }

        context.Fail("Conta ou versão de credencial inválida.");
    }

    private static JwtSettings ReadSettings(IConfiguration configuration, IHostEnvironment environment)
    {
        var configuredKey = configuration["Jwt:SigningKey"];
        var key = string.IsNullOrWhiteSpace(configuredKey) && environment.IsDevelopment()
            ? RandomNumberGenerator.GetBytes(32)
            : Convert.FromBase64String(configuredKey ?? "");
        if (key.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be a Base64-encoded key of at least 32 bytes.");

        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        var minutes = configuration.GetValue<int>("Jwt:ExpirationMinutes", 60);
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || minutes is < 1 or > 60)
            throw new InvalidOperationException("Configure Jwt:Issuer, Jwt:Audience and an expiration from 1 to 60 minutes.");

        return new JwtSettings(issuer, audience, new SymmetricSecurityKey(key), minutes);
    }
}
