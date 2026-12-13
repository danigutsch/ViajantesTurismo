using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>
/// Proves, against PostgreSQL and the real hold guard, that a subject request still reaches the document revisions
/// generated while the subject traveled on a booking they have since left, and that a held document keeps the
/// travelers of its booking in place.
/// </summary>
[TestScope(TestScope.Integration)]
public sealed class FormerTravelerSubjectRequestPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task An_access_export_for_a_former_companion_lists_the_revisions_generated_while_on_the_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        await session.Seed(SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]), ct);
        var removed = await session.RemoveCompanion(bookingId, ct);
        var caseId = await session.OpenVerified("Access", companionId, ct);

        // Act
        var export = await session.Send(new DeliverSubjectAccessExportCommand(caseId, "admin-1"), ct);

        // Assert
        removed.IsSuccess.ShouldBeTrue();
        export.Status.ShouldBe(ResultStatus.Ok);
        export.Value.Bookings.ShouldBeEmpty();
        export.Value.Documents.Select(document => document.Status).Order(StringComparer.Ordinal).ToArray().ShouldBe(
            [nameof(DocumentLifecycleStatus.DraftGenerated), nameof(DocumentLifecycleStatus.Finalized)]);
        export.Value.Documents.All(document => document.BookingId == bookingId).ShouldBeTrue();
    }

    [Fact]
    public async Task An_erasure_for_a_former_companion_deletes_the_draft_and_counts_the_kept_finalized_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]);
        await session.Seed(document, ct);
        var finalizedId = document.Lineage.Revisions.Where(revision => revision.IsFinalized).ShouldHaveSingleItem().Id;
        var removed = await session.RemoveCompanion(bookingId, ct);
        var caseId = await session.OpenVerified("Erasure", companionId, ct);

        // Act
        var erased = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var read = await session.Find(caseId, ct);
        var principalInventory = await session.Locate(principalId, ct);
        var (firstName, anonymizedAt, _) = await session.ReadSubject(companionId, bookingId, ct);

        // Assert
        removed.IsSuccess.ShouldBeTrue();
        erased.IsSuccess.ShouldBeTrue();
        var subjectCase = read.ShouldNotBeNull();
        subjectCase.Status.ShouldBe(nameof(SubjectRequestStatus.Completed));
        subjectCase.ErasedDraftRevisionCount.ShouldBe(1);
        subjectCase.RetainedFinalizedRevisionCount.ShouldBe(1);
        subjectCase.CustomerAnonymized.ShouldBe(true);
        firstName.ShouldBe(ViajantesTurismo.Admin.Domain.Customers.Customer.AnonymizedText);
        anonymizedAt.ShouldNotBeNull();
        principalInventory.Documents.ShouldHaveSingleItem().DocumentId.ShouldBe(finalizedId);
        principalInventory.Bookings.ShouldHaveSingleItem().IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task A_hold_on_the_lineage_refuses_the_erasure_of_a_former_companion_and_keeps_every_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]);
        await session.Seed(document, ct);
        var removed = await session.RemoveCompanion(bookingId, ct);
        await session.PlaceHold(document.Id, ct);
        var caseId = await session.OpenVerified("Erasure", companionId, ct);

        // Act
        var result = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var after = await session.Locate(companionId, ct);
        var read = await session.Find(caseId, ct);

        // Assert
        removed.IsSuccess.ShouldBeTrue();
        result.IsSuccess.ShouldBeTrue();
        after.Documents.Count.ShouldBe(2);
        read.ShouldNotBeNull().Status.ShouldBe(nameof(SubjectRequestStatus.Refused));
        read.RefusalReason.ShouldBe(nameof(SubjectRequestRefusalReason.DispositionHold));
    }

    [Fact]
    public async Task A_hold_on_a_booking_document_refuses_a_companion_change_and_allows_an_edit_that_keeps_the_travelers()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]);
        await session.Seed(document, ct);
        await session.PlaceHold(document.Id, ct);

        // Act
        var removed = await session.RemoveCompanion(bookingId, ct);
        var afterRefusal = await session.Locate(companionId, ct);
        var bikeChanged = await session.ChangePrincipalBike(bookingId, companionId, ct);

        // Assert
        removed.Status.ShouldBe(ResultStatus.Conflict);
        afterRefusal.Bookings.ShouldHaveSingleItem().BookingId.ShouldBe(bookingId);
        bikeChanged.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_former_companion_does_not_reach_a_revision_generated_after_leaving_the_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]);
        await session.Seed(document, ct);
        var draftId = document.Lineage.Revisions.Where(revision => !revision.IsFinalized).ShouldHaveSingleItem().Id;
        var removed = await session.RemoveCompanion(bookingId, ct);

        // Act
        await session.AddRevision(draftId, [principalId], ct);
        var companionInventory = await session.Locate(companionId, ct);
        var principalInventory = await session.Locate(principalId, ct);

        // Assert
        removed.IsSuccess.ShouldBeTrue();
        companionInventory.Documents.Select(document => document.Revision).Order().ToArray().ShouldBe([1, 2]);
        principalInventory.Documents.Select(document => document.Revision).Order().ToArray().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task A_booking_whose_travelers_never_changed_links_each_revision_once_to_both_travelers_and_to_nobody_else()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        await session.Seed(SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]), ct);

        // Act
        var principalInventory = await session.Locate(principalId, ct);
        var companionInventory = await session.Locate(companionId, ct);
        var unrelatedInventory = await session.Locate(Guid.CreateVersion7(), ct);

        // Assert
        principalInventory.Documents.Select(document => document.Revision).Order().ToArray().ShouldBe([1, 2]);
        companionInventory.Documents.Select(document => document.DocumentId).ShouldBe(
            principalInventory.Documents.Select(document => document.DocumentId));
        principalInventory.Documents.All(document => document.BookingId == bookingId).ShouldBeTrue();
        principalInventory.Bookings.ShouldHaveSingleItem().BookingId.ShouldBe(bookingId);
        unrelatedInventory.Documents.ShouldBeEmpty();
        unrelatedInventory.Bookings.ShouldBeEmpty();
    }
}
