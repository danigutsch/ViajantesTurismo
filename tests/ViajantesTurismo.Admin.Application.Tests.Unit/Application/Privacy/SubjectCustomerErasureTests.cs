using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectCustomerErasureTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;

    [Fact]
    public async Task A_sole_admin_erasure_anonymizes_the_customer_clears_booking_notes_and_restricts_financial_records()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var booking = SubjectCustomerErasureTestData.CompletedBookingWithNotes(harness, harness.Customer.Id);
        harness.Records.Link(harness.Customer.Id, new SubjectBookingRecord(booking.Id, BookingStatus.Completed, true, true, true));
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        harness.Customer.IsAnonymized.ShouldBeTrue();
        harness.Customer.PersonalInfo.FirstName.ShouldBe(Customer.AnonymizedText);
        booking.Notes.ShouldBeNull();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.CustomerAnonymized.ShouldBe(true);
        subjectCase.ErasedBookingNoteCount.ShouldBe(1);
        subjectCase.RestrictedFinancialRecordCount.ShouldBe(1);
    }

    [Fact]
    public async Task An_erasure_clears_the_discount_reason_and_keeps_the_discount_amount()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var booking = SubjectCustomerErasureTestData.CompletedBookingWithDiscountReason(harness, harness.Customer.Id);
        var totalPrice = booking.TotalPrice;
        harness.Records.Link(harness.Customer.Id, new SubjectBookingRecord(booking.Id, BookingStatus.Completed, true, true, false));
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.Discount.Reason.ShouldBeNull();
        booking.Discount.Type.ShouldBe(DiscountType.Percentage);
        booking.Discount.Amount.ShouldBe(10m);
        booking.TotalPrice.ShouldBe(totalPrice);
        harness.Cases.Cases.ShouldHaveSingleItem().ErasedBookingNoteCount.ShouldBe(1);
    }

    [Fact]
    public void Clearing_the_staff_text_of_an_unknown_booking_is_not_found()
    {
        // Arrange
        var tour = Testing.Behavior.EntityBuilders.BuildTour();

        // Act
        var result = tour.EraseBookingStaffText(Guid.CreateVersion7());

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task An_erasure_is_refused_while_the_customer_has_a_confirmed_booking()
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
        harness.Customer.IsAnonymized.ShouldBeFalse();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Refused);
        subjectCase.RefusalReason.ShouldBe(SubjectRequestRefusalReason.ActiveBooking);
    }

    [Fact]
    public async Task An_already_anonymized_customer_completes_a_second_erasure_without_changing_again()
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
        harness.Cases.Cases.ShouldHaveSingleItem().CustomerAnonymized.ShouldBe(false);
    }

    [Fact]
    public async Task The_access_export_lists_the_customer_profile_and_bookings_and_withholds_other_peoples_data()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var companion = SubjectRequestTestData.Booking(BookingStatus.Completed, isPrincipal: false, hasNotes: true, hasFinancialRecords: true);
        harness.Records.Link(harness.Customer.Id, companion);
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);

        // Act
        var export = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, AdminId), ct);

        // Assert
        export.Status.ShouldBe(ResultStatus.Ok);
        var profile = export.Value.Customer.ShouldNotBeNull();
        profile.FirstName.ShouldBe(harness.Customer.PersonalInfo.FirstName);
        profile.Email.ShouldBe(harness.Customer.ContactInfo.Email.Value);
        profile.EmergencyContactWithheld.ShouldBeTrue();
        var booking = export.Value.Bookings.ShouldHaveSingleItem();
        booking.BookingId.ShouldBe(companion.BookingId);
        booking.Role.ShouldBe("Companion");
        booking.NotesWithheld.ShouldBeTrue();
        booking.FinancialRecordsRestricted.ShouldBeTrue();
    }

    [Fact]
    public async Task The_export_of_an_unknown_or_deleted_customer_has_no_profile()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);
        harness.Customers.Delete(harness.Customer);

        // Act
        var export = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, AdminId), ct);

        // Assert
        export.Status.ShouldBe(ResultStatus.Ok);
        export.Value.Customer.ShouldBeNull();
    }
}
