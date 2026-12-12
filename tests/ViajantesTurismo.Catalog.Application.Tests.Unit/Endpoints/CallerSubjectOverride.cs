using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Rewrites the subject of validated bearer tokens, so a host can be called by a principal with a blank subject or none.</summary>
internal static class CallerSubjectOverride
{
    private static readonly string[] SubjectClaimTypes = ["sub", ClaimTypes.NameIdentifier];

    /// <summary>Replaces the subject claims of every validated token with <paramref name="subject" />, or removes them when it is null.</summary>
    public static void Apply(IServiceCollection services, string? subject) =>
        services.PostConfigureAll<JwtBearerOptions>(options =>
        {
            var events = options.Events ??= new JwtBearerEvents();
            var validated = events.OnTokenValidated;
            events.OnTokenValidated = async context =>
            {
                await validated(context);
                foreach (var identity in context.Principal?.Identities ?? [])
                {
                    foreach (var claim in identity.Claims.Where(claim => SubjectClaimTypes.Contains(claim.Type, StringComparer.Ordinal)).ToArray())
                    {
                        identity.RemoveClaim(claim);
                        if (subject is not null)
                        {
                            identity.AddClaim(new Claim(claim.Type, subject));
                        }
                    }
                }
            };
        });
}
