using System.Reflection;

namespace ViajantesTurismo.Catalog.Api;

/// <summary>
/// Identifies the Catalog API assembly, for architecture tests and as the entry point type of test hosts.
/// </summary>
public sealed class CatalogApiMarker
{
    private CatalogApiMarker()
    {
    }

    /// <summary>
    /// Gets the Catalog API assembly.
    /// </summary>
    public static Assembly Assembly => typeof(CatalogApiMarker).Assembly;
}
