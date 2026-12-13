using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Proves the data-subject request workflow against PostgreSQL, the real hold guard and the Admin transaction.</summary>
[TestScope(TestScope.Integration)]
public sealed class SubjectRequestPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_sole_admin_erasure_anonymizes_the_customer_clears_notes_deletes_the_draft_keeps_the_finalized_revision_and_audits_each_step()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId);
        await session.Seed(document, ct);
        var finalizedId = document.Lineage.Revisions.Where(revision => revision.IsFinalized).ShouldHaveSingleItem().Id;
        var draftId = document.Lineage.Revisions.Where(revision => !revision.IsFinalized).ShouldHaveSingleItem().Id;
        await session.CompleteWithNotes(bookingId, ct);
        var companionInventory = await session.Locate(companionId, ct);
        var caseId = await session.OpenVerified("Erasure", principalId, ct);

        // Act
        var erased = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var after = await session.Locate(principalId, ct);
        var read = await session.Find(caseId, ct);
        var list = await session.List(ct);
        var (firstName, anonymizedAt, notes) = await session.ReadSubject(principalId, bookingId, ct);
        var actions = await session.AuditActions(caseId, ct);
        var dispositions = await session.DispositionEntries(ct);

        // Assert
        companionInventory.Documents.Count.ShouldBe(2);
        erased.IsSuccess.ShouldBeTrue();
        after.Documents.ShouldHaveSingleItem().DocumentId.ShouldBe(finalizedId);
        var subjectCase = read.ShouldNotBeNull();
        subjectCase.Status.ShouldBe(nameof(SubjectRequestStatus.Completed));
        subjectCase.ErasedDraftRevisionCount.ShouldBe(1);
        subjectCase.RetainedFinalizedRevisionCount.ShouldBe(1);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
        list.Items.ShouldContain(item => item.Id == caseId);
        firstName.ShouldBe(ViajantesTurismo.Admin.Domain.Customers.Customer.AnonymizedText);
        anonymizedAt.ShouldNotBeNull();
        notes.ShouldBeNull();
        subjectCase.CustomerAnonymized.ShouldBe(true);
        subjectCase.ErasedBookingNoteCount.ShouldBe(1);
        subjectCase.RestrictedFinancialRecordCount.ShouldBe(0);
        actions.ShouldBe(
        [
            SubjectRequestAction.Opened,
            SubjectRequestAction.IdentityVerified,
            SubjectRequestAction.ErasureRequested,
            SubjectRequestAction.ErasureCompleted
        ]);
        dispositions.OrderBy(entry => entry.Kind).ToArray().ShouldBe(
        [
            (DocumentDispositionKind.DraftRevisionErased, draftId, document.Id),
            (DocumentDispositionKind.CustomerAnonymized, principalId, null),
            (DocumentDispositionKind.BookingStaffTextErased, bookingId, null),
            (DocumentDispositionKind.SubjectRequestOpened, caseId, null),
            (DocumentDispositionKind.SubjectIdentityVerified, caseId, null),
            (DocumentDispositionKind.SubjectErasureRequested, caseId, null),
            (DocumentDispositionKind.SubjectErasureCompleted, caseId, null)
        ]);
    }

    [Fact]
    public async Task A_hold_on_the_subjects_lineage_refuses_the_erasure_and_keeps_every_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, _) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId);
        await session.Seed(document, ct);
        await session.PlaceHold(document.Id, ct);
        var caseId = await session.OpenVerified("Erasure", principalId, ct);

        // Act
        var result = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var after = await session.Locate(principalId, ct);
        var read = await session.Find(caseId, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        after.Documents.Count.ShouldBe(2);
        read.ShouldNotBeNull().Status.ShouldBe(nameof(SubjectRequestStatus.Refused));
        read.RefusalReason.ShouldBe(nameof(SubjectRequestRefusalReason.DispositionHold));
    }

    [Fact]
    public async Task An_erasure_clears_a_discount_reason_on_a_booking_without_notes_and_keeps_the_amount()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, _) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        await session.CompleteWithDiscountReason(bookingId, ct);
        var before = await session.Locate(principalId, ct);
        var caseId = await session.OpenVerified("Erasure", principalId, ct);

        // Act
        var erased = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var after = await session.Locate(principalId, ct);
        var (amount, reason) = await session.ReadDiscount(bookingId, ct);
        var read = await session.Find(caseId, ct);

        // Assert
        before.Bookings.ShouldHaveSingleItem().HasNotes.ShouldBeTrue();
        erased.IsSuccess.ShouldBeTrue();
        after.Bookings.ShouldHaveSingleItem().HasNotes.ShouldBeFalse();
        amount.ShouldBe(10m);
        reason.ShouldBeNull();
        read.ShouldNotBeNull().ErasedBookingNoteCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_former_companion_still_reaches_the_documents_generated_while_on_the_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        await session.Seed(SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId, [principalId, companionId]), ct);
        var before = await session.Locate(companionId, ct);

        // Act
        var removed = await session.RemoveCompanion(bookingId, ct);
        var after = await session.Locate(companionId, ct);

        // Assert
        removed.IsSuccess.ShouldBeTrue();
        before.Documents.Count.ShouldBe(2);
        after.Documents.Count.ShouldBe(2);
        after.Bookings.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_access_export_lists_the_subjects_document_revisions()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, _) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        await session.Seed(SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(now, bookingId), ct);
        var caseId = await session.OpenVerified("Access", principalId, ct);

        // Act
        var export = await session.Send(new DeliverSubjectAccessExportCommand(caseId, "admin-1"), ct);
        var read = await session.Find(caseId, ct);

        // Assert
        export.Status.ShouldBe(ResultStatus.Ok);
        export.Value.Documents.Select(document => document.Status).Order(StringComparer.Ordinal).ToArray().ShouldBe(
            [nameof(DocumentLifecycleStatus.DraftGenerated), nameof(DocumentLifecycleStatus.Finalized)]);
        read.ShouldNotBeNull().ExportDeliveryCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_confirmed_booking_refuses_the_erasure_and_keeps_the_customer()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, _, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await using var session = SubjectRequestPostgreSqlSession.Create(scenario.ConnectionString);
        var caseId = await session.OpenVerified("Erasure", companionId, ct);

        // Act
        var result = await session.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var read = await session.Find(caseId, ct);
        var (_, companionAnonymizedAt, _) = await session.ReadSubject(companionId, bookingId, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        read.ShouldNotBeNull().RefusalReason.ShouldBe(nameof(SubjectRequestRefusalReason.ActiveBooking));
        companionAnonymizedAt.ShouldBeNull();
    }
}
