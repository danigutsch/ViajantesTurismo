using Microsoft.AspNetCore.Authorization;
using SharedKernel.AspNetCore.Authentication;
using ViajantesTurismo.Branding.AspNetCore;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api;

/// <summary>Registers the Catalog API security composition.</summary>
internal static class CatalogApiSecurityExtensions
{
    /// <summary>
    /// Registers Catalog and the co-hosted Branding module, which each accept only their own audience; no scheme
    /// authenticates by default.
    /// </summary>
    /// <remarks>
    /// Catalog routes that use the default or fallback policy authenticate only Catalog-audience tokens; every
    /// Branding route names its own Branding policy or is anonymous (CatalogHostedBrandingRouteTests).
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="environment">The host environment.</param>
    public static void AddCatalogAndBrandingApiSecurity(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var catalogPermissionsByRole = services.AddRolePermissions(
            configuration,
            CatalogAuthorization.RolePermissionsSectionName,
            CatalogAuthorization.PermissionsByRole);
        var brandingPermissionsByRole = services.AddRolePermissions(
            configuration,
            BrandingModule.RolePermissionsSectionName,
            BrandingModule.PermissionsByRole);
        services.AddApiSecurity(
            configuration,
            environment,
            [
                new ApiBearerScheme(CatalogAuthorization.BearerScheme, ApiAudienceNames.Catalog, catalogPermissionsByRole),
                new ApiBearerScheme(BrandingModule.BearerScheme, ApiAudienceNames.Branding, brandingPermissionsByRole)
            ])
        .AddPermissionPolicies(
            [
                CatalogAuthorization.CatalogRead,
                CatalogAuthorization.CatalogWrite,
                CatalogAuthorization.CatalogPublish,
                CatalogAuthorization.PhotoRights,
                CatalogAuthorization.MediaAi,
                CatalogAuthorization.OperationsRead
            ],
            CatalogAuthorization.BearerScheme)
        .AddBrandingPolicies()
        .SetDefaultPolicy(new AuthorizationPolicyBuilder(CatalogAuthorization.BearerScheme).RequireAuthenticatedUser().Build())
        .SetFallbackPolicy(new AuthorizationPolicyBuilder(CatalogAuthorization.BearerScheme).RequireAuthenticatedUser().Build());
    }
}
