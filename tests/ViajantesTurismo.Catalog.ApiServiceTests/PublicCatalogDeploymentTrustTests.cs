using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Api;

namespace ViajantesTurismo.Catalog.ApiServiceTests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
public sealed class PublicCatalogDeploymentTrustTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_trusted_ingress_hops_preserve_visitor_isolation_across_frontends(bool trustNetwork)
    {
        // Arrange
        var frontendConfiguration = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:ForwardLimit"] = "2"
        };
        if (trustNetwork)
        {
            frontendConfiguration["Security:ForwardedHeaders:KnownNetworks:0"] = "192.0.2.0/24";
        }
        else
        {
            frontendConfiguration["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10";
            frontendConfiguration["Security:ForwardedHeaders:KnownProxies:1"] = "192.0.2.20";
        }

        var catalogConfiguration = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:KnownProxies:0"] = "127.0.0.1",
            ["Security:ForwardedHeaders:ForwardLimit"] = "1"
        };
        await using var proxy = new PublicCatalogProxyTestScope(
            frontendConfiguration: frontendConfiguration, catalogConfiguration: catalogConfiguration);
        using var firstFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"));
        using var secondFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"), frontendReplica: 1);
        using var thirdFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"), frontendReplica: 2);
        var path = new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);
        // The network case also makes the limit observable when another address matches the allowlist.
        var attackingVisitor = trustNetwork ? "192.0.2.100" : "203.0.113.10";
        var unrelatedVisitor = trustNetwork ? "192.0.2.101" : "203.0.113.20";

        // Act
        for (var requestNumber = 0; requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit; requestNumber++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{requestNumber}, {attackingVisitor}, 192.0.2.20");
            var frontend = requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit / 2 ? firstFrontend : secondFrontend;
            using var response = await frontend.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var exhaustedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        exhaustedRequest.Headers.Add("X-Forwarded-For", $"{unrelatedVisitor}, {attackingVisitor}, 192.0.2.20");
        using var exhaustedResponse = await thirdFrontend.SendAsync(exhaustedRequest, TestContext.Current.CancellationToken);
        using var unrelatedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        unrelatedRequest.Headers.Add("X-Forwarded-For", $"{attackingVisitor}, {unrelatedVisitor}, 192.0.2.20");
        using var unrelatedResponse = await thirdFrontend.SendAsync(unrelatedRequest, TestContext.Current.CancellationToken);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        unrelatedResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_untrusted_intermediate_hop_cannot_select_a_different_visitor()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10",
            ["Security:ForwardedHeaders:ForwardLimit"] = "2"
        };
        await using var proxy = new PublicCatalogProxyTestScope(frontendConfiguration: configuration);
        using var frontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"));
        var path = new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);
        for (var requestNumber = 0; requestNumber < 120; requestNumber++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{requestNumber}, 203.0.113.10");
            using var response = await frontend.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Act
        using var exhaustedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        exhaustedRequest.Headers.Add("X-Forwarded-For", "203.0.113.20, 203.0.113.10");
        using var exhaustedResponse = await frontend.SendAsync(exhaustedRequest, TestContext.Current.CancellationToken);
        using var unrelatedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        unrelatedRequest.Headers.Add("X-Forwarded-For", "203.0.113.10, 203.0.113.20");
        using var unrelatedResponse = await frontend.SendAsync(unrelatedRequest, TestContext.Current.CancellationToken);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        unrelatedResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Frontend_admission_allowances_are_process_local_without_a_shared_quota_store()
    {
        // Arrange
        await using var proxy = new PublicCatalogProxyTestScope();
        var address = IPAddress.Parse("203.0.113.10");
        using var firstFrontend = proxy.CreateVisitor(address);
        using var secondFrontend = proxy.CreateVisitor(address, frontendReplica: 1);
        var path = new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);
        for (var requestNumber = 0; requestNumber < 120; requestNumber++)
        {
            using var response = await firstFrontend.GetAsync(path, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Act
        using var exhaustedResponse = await firstFrontend.GetAsync(path, TestContext.Current.CancellationToken);
        using var otherProcessResponse = await secondFrontend.GetAsync(path, TestContext.Current.CancellationToken);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherProcessResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Frontends_sharing_a_quota_store_spend_one_admission_allowance_per_resolved_visitor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var configuration = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10",
            ["Security:ForwardedHeaders:ForwardLimit"] = "1"
        };
        await using var proxy = new PublicCatalogProxyTestScope(frontendConfiguration: configuration, sharedQuota: new InMemorySharedFixedWindowStore());
        using var firstFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"));
        using var secondFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"), frontendReplica: 1);
        using var thirdFrontend = proxy.CreateVisitor(IPAddress.Parse("192.0.2.10"), frontendReplica: 2);
        var path = new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);
        for (var requestNumber = 0; requestNumber < 120; requestNumber++)
        {
            // Each request forges a new leftmost address; the trusted hop's rightmost entry names the visitor.
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{requestNumber}, 203.0.113.10");
            var frontend = requestNumber % 2 == 0 ? firstFrontend : secondFrontend;
            using var response = await frontend.SendAsync(request, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Act
        using var exhaustedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        exhaustedRequest.Headers.Add("X-Forwarded-For", "203.0.113.20, 203.0.113.10");
        using var exhaustedResponse = await thirdFrontend.SendAsync(exhaustedRequest, ct);
        using var unrelatedRequest = new HttpRequestMessage(HttpMethod.Get, path);
        unrelatedRequest.Headers.Add("X-Forwarded-For", "203.0.113.10, 203.0.113.20");
        using var unrelatedResponse = await thirdFrontend.SendAsync(unrelatedRequest, ct);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        exhaustedResponse.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var retryDelay = exhaustedResponse.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldNotBeNull();
        retryDelay.ShouldBeGreaterThan(TimeSpan.Zero);
        unrelatedResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Catalog_replicas_sharing_a_quota_store_spend_one_public_read_allowance()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var proxy = new PublicCatalogProxyTestScope(sharedQuota: new InMemorySharedFixedWindowStore());
        using var firstReplica = proxy.CreateDirectCatalogCaller(IPAddress.Parse("203.0.113.10"));
        using var secondReplica = proxy.CreateDirectCatalogCaller(IPAddress.Parse("203.0.113.10"), catalogReplica: 1);
        using var thirdReplica = proxy.CreateDirectCatalogCaller(IPAddress.Parse("203.0.113.10"), catalogReplica: 2);
        using var otherCaller = proxy.CreateDirectCatalogCaller(IPAddress.Parse("203.0.113.20"), catalogReplica: 2);
        var path = new Uri("/api/v1/public/catalog/tours/browse/page", UriKind.Relative);
        for (var requestNumber = 0; requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit; requestNumber++)
        {
            var replica = requestNumber % 2 == 0 ? firstReplica : secondReplica;
            using var response = await replica.GetAsync(path, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        // Act
        using var exhaustedResponse = await thirdReplica.GetAsync(path, ct);
        using var otherResponse = await otherCaller.GetAsync(path, ct);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_unavailable_quota_store_keeps_frontends_admitting_on_process_local_allowances()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new InMemorySharedFixedWindowStore { Available = false };
        await using var proxy = new PublicCatalogProxyTestScope(sharedQuota: store);
        var address = IPAddress.Parse("203.0.113.10");
        using var firstFrontend = proxy.CreateVisitor(address);
        using var secondFrontend = proxy.CreateVisitor(address, frontendReplica: 1);
        var path = new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);
        for (var requestNumber = 0; requestNumber < 120; requestNumber++)
        {
            using var response = await firstFrontend.GetAsync(path, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Act
        using var exhaustedResponse = await firstFrontend.GetAsync(path, ct);
        using var otherProcessResponse = await secondFrontend.GetAsync(path, ct);
        using var robotsResponse = await secondFrontend.GetAsync(new Uri("/robots.txt", UriKind.Relative), ct);

        // Assert
        exhaustedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherProcessResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        robotsResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        store.Increments.ShouldBe(0);
    }
}
