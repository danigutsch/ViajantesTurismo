namespace ViajantesTurismo.Catalog.Api;

/// <summary>
/// Defines Catalog API permission policies and provider-role mappings.
/// </summary>
internal static class CatalogAuthorization
{
    /// <summary>Name of the bearer authentication scheme.</summary>
    public const string BearerScheme = "CatalogBearer";
    /// <summary>The configuration section that replaces <see cref="PermissionsByRole" /> in a deployment.</summary>
    public const string RolePermissionsSectionName = "Catalog:Authorization:RolePermissions";
    /// <summary>Permission to read catalog data.</summary>
    public const string CatalogRead = "catalog.read";
    /// <summary>Permission to modify catalog data.</summary>
    public const string CatalogWrite = "catalog.write";
    /// <summary>Permission to publish catalog data.</summary>
    public const string CatalogPublish = "catalog.publish";
    /// <summary>Permission to record, approve, publish and withdraw photo credits. By default only administrators hold it.</summary>
    public const string PhotoRights = "catalog.photo-rights";
    /// <summary>Permission to use AI-assisted media features.</summary>
    public const string MediaAi = "media.ai";
    /// <summary>Permission to read operational state.</summary>
    public const string OperationsRead = "operations.read";

    /// <summary>Permissions granted to each provider role by default, keyed by role name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> PermissionsByRole
    {
        get;
    } =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            ["Admin"] = [CatalogRead, CatalogWrite, CatalogPublish, PhotoRights, MediaAi, OperationsRead],
            ["Operator"] = [CatalogRead, CatalogWrite, MediaAi]
        };
}
