using Microsoft.AspNetCore.Authorization;

namespace ViajantesTurismo.Management.Web;

/// <summary>Defines who may use Management Web at all; pages and endpoints narrow access further by role.</summary>
internal static class ManagementAuthorization
{
    /// <summary>The name of the policy that admits an authenticated user holding at least one staff role.</summary>
    internal const string StaffPolicyName = "management.staff";

    /// <summary>The name of the policy that admits an authenticated user holding the Admin role.</summary>
    internal const string AdminPolicyName = "management.admin";

    /// <summary>
    /// The name of the policy that admits every authenticated user, with or without a staff role, so that a person whom the
    /// site refuses can still end the session.
    /// </summary>
    internal const string SignOutPolicyName = "management.sign-out";

    /// <summary>The staff roles the Admin, Catalog and Branding APIs grant permissions to.</summary>
    internal static readonly string[] StaffRoles = [DocumentMaintenanceAccess.AdminRole, "Operator", "Reader", DocumentMaintenanceAccess.ControlRole];

    /// <summary>Registers the named policies and makes the staff policy the fallback of endpoints that name none.</summary>
    internal static void AddManagementAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var staff = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireRole(StaffRoles)
            .Build();
        services.AddAuthorizationBuilder()
            .AddPolicy(StaffPolicyName, staff)
            .AddPolicy(AdminPolicyName, static policy => policy.RequireAuthenticatedUser().RequireRole(DocumentMaintenanceAccess.AdminRole))
            .AddPolicy(SignOutPolicyName, static policy => policy.RequireAuthenticatedUser())
            .SetFallbackPolicy(staff);
    }
}
