using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Preconditions;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

/// <summary>Covers how tour endpoints turn each handler outcome into a response.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class TourEndpointOutcomeTests
{
    [Theory]
    [InlineData(ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData(ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    public async Task Updating_a_tour_reports_a_rejection_and_fails_on_an_outcome_no_handler_should_produce(
        ResultStatus outcome, HttpStatusCode expectedStatus)
    {
        // Arrange
        var sender = new FixedOutcomeSender(outcome);
        var (factory, _) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/tours/{Guid.CreateVersion7()}", UriKind.Relative), DtoBuilders.BuildUpdateTourDto(), ConditionalRequests.FirstVersion, ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Status.ShouldBe((int)expectedStatus);
        var carriesHandlerDetail = problem.Detail == FixedOutcomeResults.Detail;
        carriesHandlerDetail.ShouldBe(expectedStatus == HttpStatusCode.BadRequest);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_created_tour_that_can_no_longer_be_read_is_not_found()
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var (factory, _) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PostAsJsonAsync(new Uri("/api/v1/tours/", UriKind.Relative), DtoBuilders.BuildCreateTourDto(), ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        problem.ShouldNotBeNull().Status.ShouldBe(StatusCodes.Status404NotFound);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_retired_tour_is_accepted_with_its_status_location()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var (factory, _) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.DeleteAsync(
            new Uri($"/api/v1/tours/{tourId}?retirementId={Guid.CreateVersion7()}", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.Location.ShouldBe(new Uri($"/api/v1/tours/{tourId}/retirement", UriKind.Relative));
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_updated_tour_is_answered_without_content()
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var (factory, _) = OutcomeTestHost.CreateWithReads(sender);
        await using var host = factory;
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/tours/{Guid.CreateVersion7()}", UriKind.Relative), DtoBuilders.BuildUpdateTourDto(), ConditionalRequests.FirstVersion, ct);
        var body = await response.Content.ReadAsByteArrayAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        body.ShouldBeEmpty();
        sender.Requests.ShouldHaveSingleItem();
    }
}
