using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PublicVisitors;

/// <summary>
/// Verifies visitor admission across two Public Web replicas that share the System stack's Redis cache and Catalog API: the
/// stack's own Public Web process and a second replica in the test process.
/// </summary>
/// <remarks>
/// Local composition evidence only: a loopback test client stands in for the deployed ingress. Each visitor address is new, so
/// the test owns its quota entries and leaves the loopback allowance of other tests alone.
/// </remarks>
[TestScope(TestScope.System)]
[TestHost(TestHost.Aspire)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.SurfaceName, TestTraits.PublicWebSurface)]
public sealed class PublicVisitorReplicaQuotaTests(AspireSystemTestFixture fixture) : IClassFixture<AspireSystemTestFixture>
{
    // Public Web admits 120 requests per visitor per minute.
    private const int PermitLimit = 120;

    [Fact]
    public async Task Public_web_replicas_share_one_visitor_allowance_and_keep_other_visitors_admitted()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var secondReplica = await fixture.StartPublicWebReplica(ct);
        using var firstClient = new HttpClient { BaseAddress = fixture.PublicWebAppHttpUrl };
        using var secondClient = secondReplica.CreateIngressClient();
        var firstTraffic = new PublicVisitorTraffic(firstClient);
        var secondTraffic = new PublicVisitorTraffic(secondClient);
        var visitor = PublicVisitorTraffic.NewVisitor(0);
        var otherVisitor = PublicVisitorTraffic.NewVisitor(1);
        var statuses = new List<HttpStatusCode>();
        // WHY: each replica's store connects to Redis on its first decision, so both are warmed up before the visitor spends its allowance.
        await secondReplica.WaitForSharedStore(ct);
        _ = await firstTraffic.Status(otherVisitor, ct);

        // Act
        for (var requestNumber = 0; requestNumber < 2 * PermitLimit; requestNumber++)
        {
            var replica = requestNumber % 2 == 0 ? firstTraffic : secondTraffic;
            statuses.Add(await replica.Status(visitor, ct));
        }

        using var spoofed = await secondTraffic.Send($"203.0.113.7, {visitor}", ct);
        var otherOnFirst = await firstTraffic.Status(otherVisitor, ct);
        var otherOnSecond = await secondTraffic.Status(otherVisitor, ct);

        // Assert
        var admitted = statuses.Count(status => status == HttpStatusCode.NotFound);
        var rejected = statuses.Count(status => status == HttpStatusCode.TooManyRequests);
        var firstRejection = statuses.IndexOf(HttpStatusCode.TooManyRequests);
        admitted.ShouldBe(PermitLimit);
        rejected.ShouldBe(PermitLimit);
        firstRejection.ShouldBe(PermitLimit);
        spoofed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        spoofed.Headers.RetryAfter.ShouldNotBeNull();
        otherOnFirst.ShouldBe(HttpStatusCode.NotFound);
        otherOnSecond.ShouldBe(HttpStatusCode.NotFound);
    }
}
