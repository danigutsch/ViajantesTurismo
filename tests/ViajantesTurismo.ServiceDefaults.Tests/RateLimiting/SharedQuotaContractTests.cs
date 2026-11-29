using SharedKernel.Testing;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.Tests.RateLimiting;

[Trait(TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class SharedQuotaContractTests
{
    [Fact]
    public void An_unavailable_store_exception_explains_itself_without_a_store_failure()
    {
        // Arrange
        const string message = "The store is restarting.";

        // Act
        var withDefaultMessage = new SharedQuotaUnavailableException();
        var withMessage = new SharedQuotaUnavailableException(message);

        // Assert
        withDefaultMessage.Message.ShouldBe("The shared quota store is unavailable.");
        withDefaultMessage.InnerException.ShouldBeNull();
        withMessage.Message.ShouldBe(message);
        withMessage.InnerException.ShouldBeNull();
    }

    [Fact]
    public void A_limiter_needs_a_store_and_telemetry()
    {
        // Arrange
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter();

        // Act
        var withoutStore = () => new SharedFixedWindowRateLimiter("visitors", "visitor", 2, TimeSpan.FromMinutes(1), null!, probe.Telemetry);
        var withoutTelemetry = () => new SharedFixedWindowRateLimiter("visitors", "visitor", 2, TimeSpan.FromMinutes(1), counter, null!);

        // Assert
        withoutStore.ShouldThrow<ArgumentNullException>();
        withoutTelemetry.ShouldThrow<ArgumentNullException>();
    }

    [Fact]
    public void Disposing_a_limiter_releases_its_process_local_fallback()
    {
        // Arrange
        using var probe = new SharedQuotaTelemetryProbe();
        var limiter = probe.CreateLimiter(new InMemorySharedQuotaCounter(), permitLimit: 2);

        // Act
        limiter.Dispose();
        var statistics = () => limiter.GetStatistics();

        // Assert
        statistics.ShouldThrow<ObjectDisposedException>();
    }
}
