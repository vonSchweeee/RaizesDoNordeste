using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RaizesDoNordeste.Infrastructure.Persistence;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Api.Security;

public static class AuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var settings = jwt.Value;
                bearer.MapInboundClaims = false;
                bearer.RequireHttpsMetadata = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = JwtTokenService.CreateSigningKey(settings.SigningKey),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaimTypes.Subject,
                    RoleClaimType = AppClaimTypes.Role
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = EnsureAccountIsActiveAsync };
            });
        services.AddAuthorization();
        return services;
    }

    private static async Task EnsureAccountIsActiveAsync(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirst(AppClaimTypes.Subject)?.Value;
        if (!Guid.TryParse(subject, out var userId) || !RoleClaims.TryParse(context.Principal?.FindFirst(AppClaimTypes.Role)?.Value, out _))
        {
            context.Fail("The token does not identify a user.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var canAuthenticate = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.IsActive && user.AnonymizedAt == null)
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (!canAuthenticate)
        {
            context.Fail("The account is disabled.");
        }
    }
}
