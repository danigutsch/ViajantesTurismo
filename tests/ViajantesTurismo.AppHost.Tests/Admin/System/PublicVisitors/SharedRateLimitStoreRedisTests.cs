using SharedKernel.IntegrationTesting;
using SharedKernel.Testing;
using StackExchange.Redis;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PublicVisitors;

/// <summary>
/// Verifies the shared rate-limit store that Public Web and Catalog replicas register, with the application's key prefix, against the
/// run's Redis container.
/// </summary>
[TestScope(TestScope.Integration)]
[TestHost(TestHost.Aspire)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.SurfaceName, TestTraits.PublicWebSurface)]
public sealed class SharedRateLimitStoreRedisTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Concurrent_increments_from_two_replicas_are_counted_exactly_once_in_one_window()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var replicas = RedisQuotaReplicas.Connect(await shared.GetTestCacheConnectionString(ct));
        await replicas.WaitUntilConnected(ct);
        var key = RedisQuotaReplicas.NewKey();
        var window = TimeSpan.FromMinutes(1);

        // Act
        var increments = Enumerable.Range(0, 100)
            .Select(index => (index % 2 == 0 ? replicas.First : replicas.Second).Increment(key, 1, window, ct).AsTask());
        var counts = await Task.WhenAll(increments);

        // Assert
        var observed = counts.Select(count => count.Count).Order().ToArray();
        observed.ShouldBe([.. Enumerable.Range(1, 100).Select(count => (long)count)]);
        counts.ShouldAllSatisfy(count => count.ResetsIn.ShouldBeInRange(TimeSpan.FromMilliseconds(1), window));
    }

    [Fact]
    public async Task A_new_window_starts_counting_again_once_the_previous_one_expires()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var replicas = RedisQuotaReplicas.Connect(await shared.GetTestCacheConnectionString(ct));
        await replicas.WaitUntilConnected(ct);
        var key = RedisQuotaReplicas.NewKey();
        var window = TimeSpan.FromMilliseconds(500);
        var first = await replicas.First.Increment(key, 1, window, ct);
        var second = await replicas.Second.Increment(key, 1, window, ct);

        // Act
        var restarted = await Eventually.Until(
            async ct =>
            {
                var count = await replicas.First.Increment(key, 1, window, ct);
                return count.Count == 1 ? "restarted" : null;
            },
            TimeSpan.FromSeconds(10),
            ct);

        // Assert
        first.Count.ShouldBe(1);
        second.Count.ShouldBe(2);
        restarted.ShouldBe("restarted");
    }

    [Fact]
    public async Task Counts_live_under_the_application_key_prefix_and_expire_with_their_window()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await shared.GetTestCacheConnectionString(ct);
        using var replicas = RedisQuotaReplicas.Connect(connectionString);
        await replicas.WaitUntilConnected(ct);
        await using var redis = await ConnectionMultiplexer.ConnectAsync(connectionString);
        var key = RedisQuotaReplicas.NewKey();
        var window = TimeSpan.FromMinutes(1);
        _ = await replicas.First.Increment(key, 1, window, ct);
        _ = await replicas.Second.Increment(key, 1, window, ct);

        // Act
        var stored = (long)await redis.GetDatabase().StringGetAsync($"vt:rate-limit:{key}");
        var expiresIn = await redis.GetDatabase().KeyTimeToLiveAsync($"vt:rate-limit:{key}");
        var unprefixed = await redis.GetDatabase().KeyExistsAsync(key);

        // Assert
        stored.ShouldBe(2);
        expiresIn.ShouldNotBeNull().ShouldBeInRange(TimeSpan.FromMilliseconds(1), window);
        unprefixed.ShouldBeFalse();
    }
}
