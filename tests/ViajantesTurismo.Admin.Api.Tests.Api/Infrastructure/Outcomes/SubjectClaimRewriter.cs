using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Replaces the subject of every authenticated principal, or removes it, after the host's own claim mapping ran.</summary>
/// <param name="inner">The claim mapping the host registered.</param>
/// <param name="subject">The subject each principal carries afterwards, or null to leave the principal without one.</param>
internal sealed class SubjectClaimRewriter(IClaimsTransformation inner, string? subject) : IClaimsTransformation
{
    private const string SubjectClaim = "sub";

    /// <summary>Wraps the host's claim mapping so every caller of the host carries the given subject, or none.</summary>
    public static void Apply(IServiceCollection services, string? subject)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IClaimsTransformation));
        services.Remove(registered);
        services.Add(ServiceDescriptor.Describe(
            typeof(IClaimsTransformation),
            provider => new SubjectClaimRewriter(Resolve(provider, registered), subject),
            registered.Lifetime));
    }

    /// <summary>Returns a copy of the mapped principal whose identities carry only the configured subject.</summary>
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var mapped = await inner.TransformAsync(principal);
        var rewritten = new ClaimsPrincipal();
        foreach (var identity in mapped.Identities)
        {
            var claims = identity.Claims
                .Where(claim => claim.Type is not (SubjectClaim or ClaimTypes.NameIdentifier))
                .ToList();
            if (subject is not null)
            {
                claims.Add(new Claim(SubjectClaim, subject));
            }

            rewritten.AddIdentity(new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
        }

        return rewritten;
    }

    private static IClaimsTransformation Resolve(IServiceProvider provider, ServiceDescriptor registered) =>
        registered.ImplementationInstance as IClaimsTransformation
        ?? registered.ImplementationFactory?.Invoke(provider) as IClaimsTransformation
        ?? (IClaimsTransformation)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!);
}
