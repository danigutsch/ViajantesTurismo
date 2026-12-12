using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectErasureHistoryTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;

    [Fact]
    public async Task An_erasure_records_the_anonymization_and_every_covered_booking_with_identifiers_and_a_reason_code_only()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var withNotes = SubjectCustomerErasureTestData.CompletedBookingWithNotes(harness, harness.Customer.Id);
        var withoutNotes = SubjectRequestTestData.Booking(BookingStatus.Cancelled, hasNotes: false);
        harness.Records.Link(harness.Customer.Id, new SubjectBookingRecord(withNotes.Id, BookingStatus.Completed, true, true, false));
        harness.Records.Link(harness.Customer.Id, withoutNotes);
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var anonymizedAt = harness.Customer.AnonymizedAt.ShouldNotBeNull();
        var erasureEntries = harness.History.Entries.Where(entry => entry.SubjectCustomerId is null).ToArray();
        erasureEntries.Select(entry => (entry.Kind, entry.TargetId)).ShouldBe(
        [
            (DocumentDispositionKind.CustomerAnonymized, harness.Customer.Id),
            (DocumentDispositionKind.BookingStaffTextErased, withNotes.Id),
            (DocumentDispositionKind.BookingStaffTextErased, withoutNotes.BookingId),
        ]);
        foreach (var entry in erasureEntries)
        {
            (entry.OccurredAt, entry.ReasonCode, entry.DocumentLineageId, entry.ActorId)
                .ShouldBe((anonymizedAt, DocumentDispositionEntry.SubjectErasureReasonCode, null, null));
            entry.HoldBasis.ShouldBeNull();
            entry.PurposeCode.ShouldBeNull();
            entry.AuthorityReference.ShouldBeNull();
            entry.IdempotencyScope.ShouldBeNull();
            entry.IdempotencyKey.ShouldBeNull();
        }
    }

    [Fact]
    public async Task A_refused_erasure_records_no_erasure_entry()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        harness.Records.Link(harness.Customer.Id, SubjectRequestTestData.Booking(BookingStatus.Confirmed, hasNotes: true));
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        harness.Cases.Cases.ShouldHaveSingleItem().Status.ShouldBe(SubjectRequestStatus.Refused);
        harness.History.Entries.Where(entry => entry.SubjectCustomerId is null).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_erasure_of_an_anonymized_customer_records_no_second_anonymization()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        harness.Customer.Anonymize(SubjectRequestTestData.Now).IsSuccess.ShouldBeTrue();
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        harness.History.Entries.Where(entry => entry.SubjectCustomerId is null).ShouldBeEmpty();
    }
}
