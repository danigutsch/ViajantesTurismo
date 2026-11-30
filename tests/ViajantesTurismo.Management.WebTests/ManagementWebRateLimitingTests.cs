using System.Net;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.WebTests.Infrastructure;

namespace ViajantesTurismo.Management.WebTests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebRateLimitingTests
{
    [Fact]
    public async Task Login_rejects_sign_in_starts_over_the_per_address_limit_with_retry_after()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var host = await ManagementLoginRateLimitTestHost.Start(ct);
        using var client = host.GetTestClient();
        var admitted = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < ManagementWebRateLimiting.LoginPermitLimit; attempt++)
        {
            using var response = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);
            admitted.Add(response.StatusCode);
        }

        // Act
        using var rejected = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);

        // Assert
        admitted.Count.ShouldBe(60);
        admitted.ShouldNotContain(HttpStatusCode.TooManyRequests);
        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        rejected.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_limit_follows_the_configured_permits_per_minute()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var host = await ManagementLoginRateLimitTestHost.Start(ct, permitsPerMinute: "2");
        using var client = host.GetTestClient();
        using var first = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);
        using var second = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);

        // Act
        using var third = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);

        // Assert
        first.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        second.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        third.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        third.Headers.RetryAfter.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("6001")]
    public async Task A_sign_in_limit_outside_its_range_fails_startup(string permitsPerMinute)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;

        // Act
        Func<Task> start = async () =>
        {
            using var host = await ManagementLoginRateLimitTestHost.Start(ct, permitsPerMinute);
        };

        // Assert
        var failure = await start.ShouldThrow<Microsoft.Extensions.Options.OptionsValidationException>();
        failure.Message.ShouldContain(ManagementLoginRateLimitTestHost.PermitsPerMinuteKey, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_anonymous_request_to_a_protected_path_is_sent_to_the_rate_limited_sign_in_endpoint()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var host = await ManagementChallengeTestHost.Start(ct);
        using var client = host.GetTestClient();
        var requests = ManagementWebRateLimiting.LoginPermitLimit + 5;
        var locations = new List<Uri?>();

        // Act
        for (var attempt = 0; attempt < requests; attempt++)
        {
            using var response = await client.GetAsync(new Uri(ManagementChallengeTestHost.ProtectedPath + "?page=2", UriKind.Relative), ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Found);
            locations.Add(response.Headers.Location);
        }

        // Assert
        var location = locations.Distinct().ShouldHaveSingleItem().ShouldNotBeNull();
        location.AbsolutePath.ShouldBe("/login");
        location.Host.ShouldBe("localhost");
        location.Query.ShouldBe("?returnUrl=%2Fcustomers%3Fpage%3D2");
    }

    [Fact]
    public async Task An_anonymous_route_is_served_without_a_sign_in_redirect_or_a_limit()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var host = await ManagementChallengeTestHost.Start(ct);
        using var client = host.GetTestClient();
        var requests = ManagementWebRateLimiting.LoginPermitLimit + 5;
        var statuses = new List<HttpStatusCode>();

        // Act
        for (var attempt = 0; attempt < requests; attempt++)
        {
            using var response = await client.GetAsync(new Uri(ManagementChallengeTestHost.AnonymousPath, UriKind.Relative), ct);
            statuses.Add(response.StatusCode);
        }

        // Assert
        statuses.Distinct().ShouldHaveSingleItem().ShouldBe(HttpStatusCode.OK);
    }
}
