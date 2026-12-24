using JetBrains.Annotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ViajantesTurismo.ServiceDefaults.Authorization;

/// <summary>Reads the role to permission map of an API host from its deployment configuration.</summary>
[PublicAPI]
public static class RolePermissionServiceCollectionExtensions
{
    /// <summary>
    /// Returns the map the configuration section holds, or the default map when the section is absent, and validates it when the host
    /// starts. A configured map replaces the default map as a whole. Each child of the section is a role, and each of its values is a
    /// permission; both are case-sensitive.
    /// </summary>
    /// <param name="services">The services of the API host.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="sectionName">The configuration section of the map.</param>
    /// <param name="defaults">The default map. The permissions it grants are the ones the host defines.</param>
    /// <returns>The permissions each role grants.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> AddRolePermissions(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> defaults)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);
        ArgumentNullException.ThrowIfNull(defaults);

        var section = configuration.GetSection(sectionName);
        var permissionsByRole = section.Exists() ? Read(section) : defaults;

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<RolePermissionOptions>, RolePermissionOptionsValidator>());
        services.AddOptions<RolePermissionOptions>()
            .Configure(options =>
            {
                options.SectionName = sectionName;
                options.KnownPermissions = [.. defaults.Values.SelectMany(static permissions => permissions).Distinct(StringComparer.Ordinal)];
                options.PermissionsByRole = permissionsByRole;
            })
            .ValidateOnStart();

        return permissionsByRole;
    }

    private static Dictionary<string, IReadOnlyCollection<string>> Read(IConfigurationSection section) =>
        section.GetChildren().ToDictionary(static role => role.Key, ReadPermissions, StringComparer.Ordinal);

    /// <summary>
    /// Reads the listed permissions. A text written in place of the list counts as one permission, so validation reports it instead of
    /// the role silently granting nothing.
    /// </summary>
    private static IReadOnlyCollection<string> ReadPermissions(IConfigurationSection role)
    {
        var listed = role.GetChildren().Select(static permission => permission.Value ?? string.Empty);
        return string.IsNullOrEmpty(role.Value) ? [.. listed] : [role.Value, .. listed];
    }
}
