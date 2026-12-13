using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Covers how the Admin API clients answer a create that the API already has, and any other conflict.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class RepeatedCreateApiClientTests
{
    [Theory]
    [InlineData(RepeatedCreateSender.Tour, "/api/v1/tours")]
    [InlineData(RepeatedCreateSender.Customer, "/api/v1/customers")]
    [InlineData(RepeatedCreateSender.Booking, "/api/v1/bookings")]
    [InlineData(RepeatedCreateSender.StaffMember, "/api/v1/staff")]
    [InlineData(RepeatedCreateSender.SubjectRequest, "/api/v1/privacy/subject-requests")]
    public async Task A_repeated_create_is_a_conflict_with_the_location_of_the_existing_record(string record, string route)
    {
        // Arrange
        var id = Guid.CreateVersion7();
        using var httpClient = RepeatedCreateResponses.CreateClient(ApiProblemCodes.AlreadyCreated);

        // Act
        var outcome = await RepeatedCreateSender.Send(record, httpClient, id, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        outcome.Location.ShouldBe(new Uri($"{route}/{id}", UriKind.Relative));
    }

    [Theory]
    [InlineData(RepeatedCreateSender.Tour)]
    [InlineData(RepeatedCreateSender.Customer)]
    [InlineData(RepeatedCreateSender.Booking)]
    [InlineData(RepeatedCreateSender.StaffMember)]
    [InlineData(RepeatedCreateSender.SubjectRequest)]
    public async Task Any_other_conflict_of_a_create_stays_a_conflict(string record)
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient("conflict");

        // Act
        var outcome = await RepeatedCreateSender.Send(record, httpClient, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
    }

    [Fact]
    public async Task A_repeated_hold_placement_is_a_conflict_with_the_existing_hold()
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => RepeatedCreateResponses.Holds(RepeatedCreateResponses.WithdrawnHold));
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.PlaceHold(documentId, RepeatedCreateResponses.Placement(RepeatedCreateResponses.HoldId), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBe(new Uri($"/api/v1/documents/{documentId}/holds/{RepeatedCreateResponses.HoldId}", UriKind.Relative));
        outcome.Value.ShouldNotBeNull().Id.ShouldBe(RepeatedCreateResponses.HoldId);
    }

    [Fact]
    public async Task A_hold_identifier_that_another_document_uses_is_a_conflict_without_a_hold()
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => RepeatedCreateResponses.Holds(RepeatedCreateResponses.WithdrawnHold));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.PlaceHold(
            Guid.CreateVersion7(), RepeatedCreateResponses.Placement(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData(RepeatedCreateResponses.ReleasedHold)]
    [InlineData(RepeatedCreateResponses.PendingHold)]
    public async Task A_repeated_hold_release_is_a_conflict_with_the_hold_as_it_is_now(string hold)
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient(ApiProblemCodes.AlreadyCreated, () => RepeatedCreateResponses.Holds(hold));
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.ReleaseHold(
            documentId,
            RepeatedCreateResponses.HoldId,
            new ReleaseDocumentHoldDto { Id = Guid.CreateVersion7(), ReasonCode = "CLAIM-CLOSED" },
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBe(new Uri($"/api/v1/documents/{documentId}/holds/{RepeatedCreateResponses.HoldId}", UriKind.Relative));
        outcome.Value.ShouldNotBeNull().Id.ShouldBe(RepeatedCreateResponses.HoldId);
    }

    [Fact]
    public async Task A_repeated_hold_release_that_was_withdrawn_meanwhile_is_a_conflict()
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => RepeatedCreateResponses.Holds(RepeatedCreateResponses.WithdrawnHold));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ReleaseHold(
            Guid.CreateVersion7(),
            RepeatedCreateResponses.HoldId,
            new ReleaseDocumentHoldDto { Id = Guid.CreateVersion7(), ReasonCode = "CLAIM-CLOSED" },
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task A_repeated_hold_release_whose_hold_cannot_be_read_reports_the_read_failure()
    {
        // Arrange
        using var httpClient = RepeatedCreateResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ReleaseHold(
            Guid.CreateVersion7(),
            RepeatedCreateResponses.HoldId,
            new ReleaseDocumentHoldDto { Id = Guid.CreateVersion7(), ReasonCode = "CLAIM-CLOSED" },
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldNotBe(HttpOutcomeKind.Succeeded);
        outcome.Kind.ShouldNotBe(HttpOutcomeKind.Conflict);
        outcome.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
