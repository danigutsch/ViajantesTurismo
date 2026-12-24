using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Blazor.Site.Theming;
using SharedKernel.Branding.AspNetCore;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.Branding.AspNetCore;

/// <summary>
/// Composes the Branding HTTP module into Catalog.Api: routes, validation, the revision-aware writer, cache,
/// rate limits, CORS, permissions, and the Branding OpenAPI boundary documents.
/// </summary>
public static class BrandingModule
{
    /// <summary>The bearer scheme a co-hosting API registers for the Branding audience.</summary>
    public const string BearerScheme = "BrandingBearer";

    /// <summary>The configuration section that replaces <see cref="PermissionsByRole" /> in a deployment.</summary>
    public const string RolePermissionsSectionName = "Branding:Authorization:RolePermissions";

    /// <summary>The Branding role-to-permission table that applies by default.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> PermissionsByRole => BrandingAuthorization.PermissionsByRole;

    /// <summary>Adds Branding persistence, the outbox, and the SharedKernel Branding HTTP services.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="addOutboxRelay">Whether this host relays the Branding outbox.</param>
    /// <typeparam name="TBuilder">The host builder type.</typeparam>
    /// <returns>The host builder.</returns>
    public static TBuilder AddBrandingModule<TBuilder>(this TBuilder builder, bool addOutboxRelay)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddBrandingHttp(
            builder.Configuration,
            new BrandingEndpointOptions
            {
                AllowedFontFamilies = BrandingDefaults.AllowedFonts,
                DefaultSettings = BrandingDefaults.CreateDto(),
                ReadPolicy = BrandingAuthorization.BrandingRead,
                WritePolicy = BrandingAuthorization.BrandingWrite,
                AdditionalValidation = static settings => BrandingSiteTheme.Validate(settings, BrandingDefaults.AllowedFonts)
            });
        builder.AddBrandingInfrastructure(addOutboxRelay);
        return builder;
    }

    /// <summary>
    /// Adds the Branding read and write policies, which only <see cref="BearerScheme" /> (Branding-audience) tokens
    /// satisfy.
    /// </summary>
    /// <param name="authorization">The authorization builder.</param>
    /// <returns>The authorization builder.</returns>
    public static AuthorizationBuilder AddBrandingPolicies(this AuthorizationBuilder authorization)
    {
        ArgumentNullException.ThrowIfNull(authorization);

        return authorization.AddPermissionPolicies([BrandingAuthorization.BrandingRead, BrandingAuthorization.BrandingWrite], BearerScheme);
    }

    /// <summary>Maps the public and management Branding routes.</summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapBrandingModule(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        // WHY: Clients group operations by tag, so the routes keep the tag of the published contract.
        endpoints.MapGroup(string.Empty).WithTags("BrandingEndpoints").MapBrandingEndpoints();
        return endpoints;
    }
}
