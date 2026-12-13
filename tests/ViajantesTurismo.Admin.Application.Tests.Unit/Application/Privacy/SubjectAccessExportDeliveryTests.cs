using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectAccessExportDeliveryTests
{
    [Theory]
    [InlineData(" ")]
    [InlineData(" admin-0001")]
    public async Task An_access_export_requested_by_an_actor_that_is_not_an_opaque_identifier_is_not_delivered(string actorId)
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);
        var savesBefore = harness.UnitOfWork.SaveEntitiesCallCount;

        // Act
        var result = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, actorId), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.Cases.Cases.ShouldHaveSingleItem().ExportDeliveryCount.ShouldBe(0);
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Every_delivery_of_an_access_export_is_counted_and_lists_the_bookings_and_documents_in_creation_order()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);
        var bookingId = Guid.CreateVersion7();
        var lineageId = Guid.CreateVersion7();
        var created = SubjectRequestTestData.Now.UtcDateTime.AddDays(-10);
        var replacement = new SubjectDocumentRecord(Guid.CreateVersion7(), lineageId, bookingId, DocumentType.BookingConfirmationContract, DocumentLifecycleStatus.DraftGenerated, 2, created.AddDays(1), null);
        var original = new SubjectDocumentRecord(Guid.CreateVersion7(), lineageId, bookingId, DocumentType.BookingConfirmationContract, DocumentLifecycleStatus.Finalized, 1, created, created.AddHours(2));
        harness.Records.Link(harness.Customer.Id, replacement);
        harness.Records.Link(harness.Customer.Id, original);
        harness.Records.Link(harness.Customer.Id, new SubjectBookingRecord(bookingId, BookingStatus.Confirmed, IsPrincipal: false, HasNotes: true, HasFinancialRecords: true));
        var command = new DeliverSubjectAccessExportCommand(caseId, SubjectRequestTestData.AdminId);

        // Act
        var first = await harness.Export.Handle(command, ct);
        var second = await harness.Export.Handle(command, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        second.Value.SubjectCustomerId.ShouldBe(harness.Customer.Id);
        var booking = second.Value.Bookings.ShouldHaveSingleItem();
        (booking.BookingId, booking.Status, booking.Role, booking.NotesWithheld, booking.FinancialRecordsRestricted)
            .ShouldBe((bookingId, "Confirmed", "Companion", true, true));
        second.Value.Documents.Select(document => document.DocumentId).ShouldBe([original.DocumentId, replacement.DocumentId]);
        second.Value.Documents[0].FinalizedAt.ShouldBe(new DateTimeOffset(created.AddHours(2), TimeSpan.Zero));
        second.Value.Documents[1].FinalizedAt.ShouldBeNull();
        harness.Cases.Cases.ShouldHaveSingleItem().ExportDeliveryCount.ShouldBe(2);
    }
}
