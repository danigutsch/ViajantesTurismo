using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using SharedKernel.AspNetCore.Authentication;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Makes every validated test token carry a raw permission claim, as a token that names a permission directly would.</summary>
internal static class RawPermissionClaim
{
    /// <summary>Adds <paramref name="permission" /> as a permission claim to the principal of every validated token.</summary>
    /// <param name="services">The host services.</param>
    /// <param name="permission">The permission the token claims.</param>
    public static void Add(IServiceCollection services, string permission)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.PostConfigureAll<JwtBearerOptions>(options =>
        {
            var onTokenValidated = options.Events.OnTokenValidated;
            options.Events.OnTokenValidated = async context =>
            {
                await onTokenValidated(context);
                var identity = context.Principal?.Identity as ClaimsIdentity
                    ?? throw new InvalidOperationException("The test token requires a claims identity.");
                identity.AddClaim(new Claim(ApiAuthenticationDefaults.PermissionClaimType, permission));
            };
        });
    }
}
