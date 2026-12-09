using System.Net;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
public sealed class ApiRequestLimitsTests
{
    [Fact]
    public async Task API_hosts_cap_the_request_body_and_bound_slow_transports()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: null, browser: false, ct);

        // Act
        var limits = host.Limits;

        // Assert
        limits.MaxRequestBodySize.ShouldBe(8 * 1024 * 1024);
        var minimumRate = limits.MinRequestBodyDataRate.ShouldNotBeNull();
        minimumRate.BytesPerSecond.ShouldBe(1_024);
        minimumRate.GracePeriod.ShouldBe(TimeSpan.FromSeconds(5));
        limits.RequestHeadersTimeout.ShouldBe(TimeSpan.FromSeconds(30));
        limits.KeepAliveTimeout.ShouldBe(TimeSpan.FromSeconds(130));
    }

    [Fact]
    public async Task Multipart_uploads_have_a_two_minute_deadline_policy()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: null, browser: false, ct);

        // Act
        var timeout = host.MultipartUploadTimeout;

        // Assert
        timeout.ShouldBe(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task An_endpoint_that_exceeds_its_request_timeout_answers_gateway_timeout()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: null, browser: false, ct);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(ServiceDefaultsWebHost.SlowPath, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
    }

    [Fact]
    public void Request_limits_require_their_targets()
    {
        // Arrange
        Action configureLimits = () => _ = ApiRequestLimits.ConfigureApiRequestLimits(null!);
        Action addTimeout = () => _ = ApiRequestLimits.AddMultipartUploadTimeout(null!);
        Action useTimeouts = () => _ = ApiRequestLimits.UseApiRequestTimeouts(null!);

        // Act
        var webHost = configureLimits.ShouldThrow<ArgumentNullException>();
        var services = addTimeout.ShouldThrow<ArgumentNullException>();
        var app = useTimeouts.ShouldThrow<ArgumentNullException>();

        // Assert
        webHost.ParamName.ShouldBe("webHost");
        services.ParamName.ShouldBe("services");
        app.ParamName.ShouldBe("app");
    }
}
