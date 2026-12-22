namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Lists the mutation endpoints that every caller without the matching permission must be refused.</summary>
internal static class AdminMutationRoutes
{
    private const string Id = "1d02ec44-41b5-4d3a-878b-89f53261a803";

    /// <summary>Gets the method and path of each protected mutation endpoint.</summary>
    public static IReadOnlyList<(string Method, string Path)> Protected
    {
        get;
    } =
    [
        ("POST", "/api/v1/tours/"),
        ("PUT", $"/api/v1/tours/{Id}"),
        ("POST", "/api/v1/customers/"),
        ("PUT", $"/api/v1/customers/{Id}"),
        ("POST", "/api/v1/customers/import/"),
        ("POST", "/api/v1/customers/import/commit"),
        ("POST", "/api/v1/bookings/"),
        ("PUT", $"/api/v1/bookings/{Id}/discount"),
        ("PUT", $"/api/v1/bookings/{Id}/details"),
        ("DELETE", $"/api/v1/bookings/{Id}"),
        ("POST", $"/api/v1/bookings/{Id}/cancel"),
        ("POST", $"/api/v1/bookings/{Id}/confirm"),
        ("PATCH", $"/api/v1/bookings/{Id}/notes"),
        ("POST", $"/api/v1/bookings/{Id}/complete"),
        ("POST", $"/api/v1/bookings/{Id}/finances/receipts"),
    ];
}
