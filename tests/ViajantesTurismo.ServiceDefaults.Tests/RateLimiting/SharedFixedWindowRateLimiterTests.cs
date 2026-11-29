using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;
using SharedKernel.Testing;

namespace ViajantesTurismo.ServiceDefaults.Tests.RateLimiting;

[Trait(TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class SharedFixedWindowRateLimiterTests
{
    [Fact]
    public async Task Admits_requests_until_the_shared_count_passes_the_limit_and_reports_when_the_window_resets()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter { ResetsIn = TimeSpan.FromSeconds(42) };
        await using var limiter = probe.CreateLimiter(counter, permitLimit: 2);

        // Act
        using var first = await limiter.AcquireAsync(1, ct);
        using var second = await limiter.AcquireAsync(1, ct);
        using var third = await limiter.AcquireAsync(1, ct);

        // Assert
        first.IsAcquired.ShouldBeTrue();
        second.IsAcquired.ShouldBeTrue();
        third.IsAcquired.ShouldBeFalse();
        var reportsRetryAfter = third.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter);
        reportsRetryAfter.ShouldBeTrue();
        retryAfter.ShouldBe(TimeSpan.FromSeconds(42));
        third.MetadataNames.ShouldHaveSingleItem().ShouldBe(MetadataName.RetryAfter.Name);
        probe.FallbackPolicies.ShouldBeEmpty();
    }

    [Fact]
    public async Task Replicas_sharing_a_store_spend_one_allowance_per_visitor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter();
        await using var firstReplica = probe.CreateLimiter(counter, permitLimit: 2);
        await using var secondReplica = probe.CreateLimiter(counter, permitLimit: 2);
        await using var secondReplicaOtherVisitor = probe.CreateLimiter(counter, permitLimit: 2, storeKey: "other-visitor");
        using var firstLease = await firstReplica.AcquireAsync(1, ct);
        using var secondLease = await firstReplica.AcquireAsync(1, ct);

        // Act
        using var exhausted = await secondReplica.AcquireAsync(1, ct);
        using var otherVisitor = await secondReplicaOtherVisitor.AcquireAsync(1, ct);

        // Assert
        firstLease.IsAcquired.ShouldBeTrue();
        secondLease.IsAcquired.ShouldBeTrue();
        exhausted.IsAcquired.ShouldBeFalse();
        otherVisitor.IsAcquired.ShouldBeTrue();
    }

    [Fact]
    public async Task Synchronous_attempts_defer_to_the_shared_store()
    {
        // Arrange
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter();
        await using var limiter = probe.CreateLimiter(counter, permitLimit: 2);

        // Act
        using var lease = limiter.AttemptAcquire(1);

        // Assert
        lease.IsAcquired.ShouldBeFalse();
        lease.MetadataNames.ShouldBeEmpty();
        var reportsRetryAfter = lease.TryGetMetadata(MetadataName.RetryAfter.Name, out _);
        reportsRetryAfter.ShouldBeFalse();
        counter.Increments.ShouldBe(0);
    }

    [Fact]
    public async Task An_unavailable_store_falls_back_to_the_process_local_allowance_and_counts_each_fallback()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter { Available = false };
        await using var limiter = probe.CreateLimiter(counter, permitLimit: 2);

        // Act
        using var first = await limiter.AcquireAsync(1, ct);
        using var second = await limiter.AcquireAsync(1, ct);
        using var third = await limiter.AcquireAsync(1, ct);

        // Assert
        first.IsAcquired.ShouldBeTrue();
        second.IsAcquired.ShouldBeTrue();
        third.IsAcquired.ShouldBeFalse();
        var reportsRetryAfter = third.TryGetMetadata(MetadataName.RetryAfter, out _);
        reportsRetryAfter.ShouldBeTrue();
        probe.FallbackPolicies.ShouldBe(["visitors", "visitors", "visitors"]);
        var warning = probe.Logger.Records.ShouldHaveSingleItem();
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.EventId.Id.ShouldBe(2);
        warning.Message.ShouldContain("visitors", StringComparison.Ordinal);
        warning.Message.ShouldContain(nameof(TimeoutException), StringComparison.Ordinal);
        warning.Exception.ShouldBeNull();
    }

    [Fact]
    public async Task A_recovered_store_is_reported_once_and_shared_counts_resume()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter { Available = false };
        await using var limiter = probe.CreateLimiter(counter, permitLimit: 2);
        using var duringOutage = await limiter.AcquireAsync(1, ct);
        counter.Available = true;

        // Act
        using var first = await limiter.AcquireAsync(1, ct);
        using var second = await limiter.AcquireAsync(1, ct);

        // Assert
        duringOutage.IsAcquired.ShouldBeTrue();
        first.IsAcquired.ShouldBeTrue();
        second.IsAcquired.ShouldBeTrue();
        counter.Increments.ShouldBe(2);
        probe.FallbackPolicies.ShouldHaveSingleItem();
        var records = probe.Logger.Records;
        records.Select(record => record.EventId.Id).ShouldBe([2, 3]);
        records[1].Level.ShouldBe(LogLevel.Information);
    }

    [Fact]
    public async Task The_process_local_fallback_window_follows_the_partition_replenisher()
    {
        // Arrange
        using var probe = new SharedQuotaTelemetryProbe();
        var counter = new InMemorySharedQuotaCounter();

        // Act
        await using var limiter = probe.CreateLimiter(counter, permitLimit: 2);

        // Assert
        limiter.IsAutoReplenishing.ShouldBeFalse();
        limiter.ReplenishmentPeriod.ShouldBe(TimeSpan.FromMinutes(1));
        limiter.IdleDuration.ShouldNotBeNull();
        limiter.GetStatistics().ShouldNotBeNull().CurrentAvailablePermits.ShouldBe(2);
    }

    [Theory]
    [InlineData("Development", LogLevel.Information)]
    [InlineData("Production", LogLevel.Warning)]
    public void A_policy_without_a_shared_store_reports_its_process_local_allowance_once(string environmentName, LogLevel expectedLevel)
    {
        // Arrange
        using var probe = new SharedQuotaTelemetryProbe(environmentName);

        // Act
        probe.Telemetry.ProcessLocal("visitors");
        probe.Telemetry.ProcessLocal("visitors");

        // Assert
        var record = probe.Logger.Records.ShouldHaveSingleItem();
        record.Level.ShouldBe(expectedLevel);
        record.EventId.Id.ShouldBe(1);
        record.Message.ShouldContain("visitors", StringComparison.Ordinal);
    }
}
