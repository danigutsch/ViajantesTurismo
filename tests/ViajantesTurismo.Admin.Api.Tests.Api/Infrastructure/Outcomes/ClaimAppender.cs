using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Adds one claim to the authenticated principal, as an identity provider that sends that claim would.</summary>
/// <param name="inner">The registered transformation.</param>
/// <param name="type">The claim type.</param>
/// <param name="value">The claim value.</param>
internal sealed class ClaimAppender(IClaimsTransformation inner, string type, string value) : IClaimsTransformation
{
    /// <summary>Wraps the registered transformation so every principal also carries the claim.</summary>
    /// <param name="services">The host services.</param>
    /// <param name="type">The claim type.</param>
    /// <param name="value">The claim value.</param>
    public static void Apply(IServiceCollection services, string type, string value)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IClaimsTransformation));
        services.Remove(registered);
        services.Add(ServiceDescriptor.Describe(
            typeof(IClaimsTransformation),
            provider => new ClaimAppender(Resolve(provider, registered), type, value),
            registered.Lifetime));
    }

    /// <inheritdoc />
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var mapped = await inner.TransformAsync(principal);
        var rewritten = new ClaimsPrincipal();
        foreach (var identity in mapped.Identities)
        {
            var claims = identity.Claims.Where(claim => claim.Type != type).Append(new Claim(type, value));
            rewritten.AddIdentity(new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
        }

        return rewritten;
    }

    private static IClaimsTransformation Resolve(IServiceProvider provider, ServiceDescriptor registered) =>
        registered.ImplementationInstance as IClaimsTransformation
        ?? registered.ImplementationFactory?.Invoke(provider) as IClaimsTransformation
        ?? (IClaimsTransformation)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!);
}
