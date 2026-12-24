using Microsoft.Extensions.Options;

namespace ViajantesTurismo.ServiceDefaults.Authorization;

/// <summary>Fails startup when a role grants a permission the host does not define, or when no role holds a permission it defines.</summary>
internal sealed class RolePermissionOptionsValidator : IValidateOptions<RolePermissionOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, RolePermissionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var granted = options.PermissionsByRole.Values.SelectMany(static permissions => permissions);
        string[] failures =
        [
            .. options.PermissionsByRole.SelectMany(role => role.Value
                .Except(options.KnownPermissions, StringComparer.Ordinal)
                .Select(permission => $"{options.SectionName}:{role.Key} grants the unknown permission '{permission}'.")),
            .. options.KnownPermissions
                .Except(granted, StringComparer.Ordinal)
                .Select(permission => $"{options.SectionName} grants '{permission}' to no role.")
        ];

        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
