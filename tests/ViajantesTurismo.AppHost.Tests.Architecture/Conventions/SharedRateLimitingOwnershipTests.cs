using System.Reflection;
using System.Threading.RateLimiting;
using SharedKernel.AspNetCore.RateLimiting;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Public.Web.Components;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Verifies that the shared fixed-window store, partition limiter, key digest and fallback come from SharedKernel, while the
/// application keeps its policy names, limits, routes, key prefix and degraded-mode decision.
/// </summary>
public sealed class SharedRateLimitingOwnershipTests
{
    private static readonly Assembly[] ApplicationHosts =
    [
        typeof(SharedRateLimitingExtensions).Assembly,
        typeof(App).Assembly,
        CatalogApiMarker.Assembly,
        ApiMarker.Assembly,
    ];

    [Fact]
    public void Service_defaults_rate_limiting_holds_only_the_store_registration()
    {
        // Arrange
        var serviceDefaults = typeof(SharedRateLimitingExtensions).Assembly;

        // Act
        var types = serviceDefaults.GetTypes()
            .Where(type => type.Namespace == typeof(SharedRateLimitingExtensions).Namespace && !type.IsNested)
            .Select(type => type.Name)
            .ToArray();

        // Assert
        types.ShouldBe([nameof(SharedRateLimitingExtensions)]);
    }

    [Fact]
    public void Application_hosts_define_no_rate_limiter_lease_or_shared_store()
    {
        // Arrange
        Type[] libraryContracts = [typeof(RateLimiter), typeof(RateLimitLease), typeof(ISharedFixedWindowStore)];

        // Act
        var owned = ApplicationHosts
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => libraryContracts.Any(contract => contract.IsAssignableFrom(type)))
            .Select(type => type.FullName)
            .ToArray();

        // Assert
        owned.ShouldBeEmpty();
    }
}
