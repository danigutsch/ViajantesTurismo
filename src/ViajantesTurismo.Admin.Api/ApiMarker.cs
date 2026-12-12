namespace ViajantesTurismo.Admin.Api;

/// <summary>
/// Identifies the Admin API assembly, for architecture tests and as the entry point type of test hosts.
/// </summary>
public sealed class ApiMarker
{
    private ApiMarker()
    {
    }

    /// <summary>
    /// Gets the API assembly.
    /// </summary>
    public static System.Reflection.Assembly Assembly => typeof(ApiMarker).Assembly;
}
