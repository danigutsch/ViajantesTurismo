using SharedKernel.Testing;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.Tests.RateLimiting;

[Trait(TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class SharedRateLimitStoreRegistrationTests
{
    [Fact]
    public void Without_a_connection_string_quotas_stay_process_local()
    {
        // Arrange
        using var host = new SharedRateLimitStoreHost(connectionString: null);

        // Act
        var hasSharedStore = host.HasSharedStore;
        host.ReportProcessLocal("visitors");

        // Assert
        hasSharedStore.ShouldBeFalse();
    }

    [Fact]
    public void A_configured_store_is_shared_without_gating_readiness_on_redis()
    {
        // Arrange
        using var host = new SharedRateLimitStoreHost("127.0.0.1:1,connectTimeout=200");

        // Act
        var hasSharedStore = host.HasSharedStore;
        var healthChecks = host.HealthCheckNames;

        // Assert
        hasSharedStore.ShouldBeTrue();
        healthChecks.ShouldNotContain(name => name.Contains("Redis", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_unreachable_store_fails_fast_as_unavailable()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var host = new SharedRateLimitStoreHost("127.0.0.1:1,connectTimeout=200");

        // Act
        var increment = async () => await host.Increment("visitor", ct);

        // Assert
        var unavailable = await increment.ShouldThrow<SharedQuotaUnavailableException>();
        unavailable.InnerException.ShouldNotBeNull();
    }
}
