using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers how booking endpoints turn each handler outcome into a response.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class BookingEndpointOutcomeTests
{
    [Theory]
    [InlineData("POST", "cancel")]
    [InlineData("POST", "complete")]
    [InlineData("POST", "confirm")]
    [InlineData("PUT", "discount")]
    [InlineData("PUT", "details")]
    [InlineData("PATCH", "notes")]
    public async Task A_completed_booking_change_returns_the_booking_as_it_now_reads(string method, string action)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(action);
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var (factory, queries) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = AdminMediatorDispatchEndpointTestsHelpers.CreateBookingRequest(method, queries.Booking.Id, action);
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.SendAsync(request, ct);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.RootElement.GetProperty("id").GetGuid().ShouldBe(queries.Booking.Id);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("POST", "cancel", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("POST", "confirm", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("POST", "complete", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("POST", "complete", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData("DELETE", "", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("PUT", "discount", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("PUT", "discount", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData("PUT", "details", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("PUT", "details", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData("PATCH", "notes", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    public async Task A_refused_booking_change_reports_the_refusal_with_its_detail(
        string method, string action, ResultStatus outcome, HttpStatusCode expectedStatus)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(action);
        var sender = new FixedOutcomeSender(outcome);
        var (factory, queries) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = AdminMediatorDispatchEndpointTestsHelpers.CreateBookingRequest(method, queries.Booking.Id, action);
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.SendAsync(request, ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Detail.ShouldBe(FixedOutcomeResults.Detail);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_deleted_booking_answers_with_no_content()
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var (factory, queries) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = AdminMediatorDispatchEndpointTestsHelpers.CreateBookingRequest("DELETE", queries.Booking.Id, string.Empty);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(ResultStatus.Conflict, HttpStatusCode.Conflict, FixedOutcomeResults.Detail)]
    [InlineData(ResultStatus.Ok, HttpStatusCode.NotFound, null)]
    public async Task Creating_a_booking_reports_a_conflict_or_a_booking_that_can_no_longer_be_read(
        ResultStatus outcome, HttpStatusCode expectedStatus, string? expectedDetail)
    {
        // Arrange
        var sender = new FixedOutcomeSender(outcome);
        var (factory, _) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PostAsJsonAsync(new Uri("/api/v1/bookings/", UriKind.Relative), DtoBuilders.BuildCreateBookingDto(), ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Status.ShouldBe((int)expectedStatus);
        if (expectedDetail is not null)
        {
            problem.Detail.ShouldBe(expectedDetail);
        }

        sender.Requests.ShouldHaveSingleItem();
    }
}
