namespace ViajantesTurismo.Testing;

/// <summary>A role to permission map that a test changes from an application's default and writes as deployment settings.</summary>
/// <param name="defaults">The default map of the application.</param>
public sealed class RolePermissionMap(IReadOnlyDictionary<string, IReadOnlyCollection<string>> defaults)
{
    private readonly Dictionary<string, List<string>> permissionsByRole =
        defaults.ToDictionary(role => role.Key, role => role.Value.ToList(), StringComparer.Ordinal);

    /// <summary>Gives a role one more permission.</summary>
    public RolePermissionMap Grant(string role, string permission)
    {
        permissionsByRole[role].Add(permission);
        return this;
    }

    /// <summary>Takes one permission away from a role.</summary>
    public RolePermissionMap Revoke(string role, string permission)
    {
        permissionsByRole[role].Remove(permission);
        return this;
    }

    /// <summary>Writes the whole map below the configuration section.</summary>
    public void WriteTo(IDictionary<string, string?> configuration, string section)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        foreach (var (role, permissions) in permissionsByRole)
        {
            for (var index = 0; index < permissions.Count; index++)
            {
                configuration[$"{section}:{role}:{index}"] = permissions[index];
            }
        }
    }
}
