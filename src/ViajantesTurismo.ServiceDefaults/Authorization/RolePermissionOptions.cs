namespace ViajantesTurismo.ServiceDefaults.Authorization;

/// <summary>The role to permission map that one API host applies, with what is needed to validate it.</summary>
internal sealed class RolePermissionOptions
{
    /// <summary>Gets or sets the configuration section that can replace the default map.</summary>
    public string SectionName
    {
        get; set;
    } = string.Empty;

    /// <summary>Gets or sets every permission the host defines.</summary>
    public IReadOnlyCollection<string> KnownPermissions
    {
        get; set;
    } = [];

    /// <summary>Gets or sets the permissions each role grants.</summary>
    public IReadOnlyDictionary<string, IReadOnlyCollection<string>> PermissionsByRole
    {
        get; set;
    } = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
}
