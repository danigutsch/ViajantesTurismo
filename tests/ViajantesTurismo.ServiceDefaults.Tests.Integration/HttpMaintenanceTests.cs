using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
public sealed class HttpMaintenanceTests
{
    [Fact]
    public async Task An_API_host_in_maintenance_answers_application_requests_with_a_non_cacheable_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: "true", browser: false, ct);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(ServiceDefaultsWebHost.WorkPath, UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        body.ShouldContain("\"title\":\"Scheduled maintenance\"", StringComparison.Ordinal);
        body.ShouldNotContain("working", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_browser_host_in_maintenance_answers_application_requests_with_a_non_cacheable_page()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: "true", browser: true, ct);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(ServiceDefaultsWebHost.WorkPath, UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var contentType = response.Content.Headers.ContentType.ShouldNotBeNull();
        contentType.MediaType.ShouldBe("text/html");
        contentType.CharSet.ShouldBe("utf-8");
        body.ShouldContain("<h1>Scheduled maintenance</h1>", StringComparison.Ordinal);
        body.ShouldContain("Please try again later.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_in_maintenance_keeps_answering_its_health_endpoints_and_reports_readiness_unhealthy(bool browser)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance: "true", browser, ct);
        using var client = host.CreateClient();

        // Act
        var readiness = await client.GetStringAsync(new Uri(host.HealthPath, UriKind.Relative), ct);
        var liveness = await client.GetStringAsync(new Uri(host.AlivePath, UriKind.Relative), ct);
        var plannedMaintenance = await host.CheckPlannedMaintenance(ct);

        // Assert
        readiness.ShouldBe("ready");
        liveness.ShouldBe("alive");
        host.HasPlannedMaintenanceCheck.ShouldBeTrue();
        plannedMaintenance.ShouldBe(HealthStatus.Unhealthy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task A_host_outside_maintenance_serves_application_requests_and_has_no_maintenance_check(string? maintenance)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await ServiceDefaultsWebHost.Start(maintenance, browser: true, ct);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(ServiceDefaultsWebHost.WorkPath, UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldBe("working");
        host.HasPlannedMaintenanceCheck.ShouldBeFalse();
    }

    [Fact]
    public void Maintenance_readiness_requires_a_builder()
    {
        // Arrange
        Action add = () => _ = HttpMaintenanceExtensions.AddHttpMaintenanceReadiness(null!);

        // Act
        var exception = add.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("builder");
    }

    [Fact]
    public void Maintenance_responses_require_a_host()
    {
        // Arrange
        WebApplication? app = null;
        Action use = () => app!.UseHttpMaintenance(enabled: true, browser: true);

        // Act
        var exception = use.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("app");
    }
}
