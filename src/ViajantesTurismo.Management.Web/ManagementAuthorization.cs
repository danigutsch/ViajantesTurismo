using Microsoft.AspNetCore.Authorization;

namespace ViajantesTurismo.Management.Web;

/// <summary>Defines who may use Management Web at all; pages and endpoints narrow access further by role.</summary>
internal static class ManagementAuthorization
{
    /// <summary>The staff roles the Admin, Catalog and Branding APIs grant permissions to.</summary>
    internal static readonly string[] StaffRoles = [DocumentMaintenanceAccess.AdminRole, "Operator", "Reader", DocumentMaintenanceAccess.ControlRole];

    /// <summary>The policy that admits an authenticated user holding at least one staff role.</summary>
    internal static readonly AuthorizationPolicy StaffPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole(StaffRoles)
        .Build();
}
