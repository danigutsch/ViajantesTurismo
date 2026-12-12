using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>
/// Covers the required-source matrix of the tour service contract: each required source record and bound field
/// group blocks generation with a named validation result, while pricing and payment state never block it.
/// </summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractDraftRequiredSourceTests
{
    private const string PersonalDataMarker = "SYNTHETIC_TRAVELER_NAME_5D21";

    [Theory]
    [InlineData(DocumentSourceKind.Booking, ResultStatus.NotFound, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentSourceKind.PrimaryCustomer, ResultStatus.NotFound, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentSourceKind.CompanionCustomer, ResultStatus.NotFound, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentSourceKind.Tour, ResultStatus.NotFound, DocumentAuditReasonCode.TourNotFound)]
    public async Task A_missing_required_source_record_blocks_generation_with_a_metadata_only_rejection(
        DocumentSourceKind missingSource, ResultStatus expectedStatus, DocumentAuditReasonCode expectedReason)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var bookingRead = missingSource switch
        {
            DocumentSourceKind.Booking => DocumentBookingSourceRead.MissingBooking(),
            DocumentSourceKind.PrimaryCustomer => DocumentBookingSourceRead.MissingPrimaryCustomer(),
            DocumentSourceKind.CompanionCustomer => DocumentBookingSourceRead.MissingCompanionCustomer(),
            _ => DocumentBookingSourceRead.Found(booking),
        };
        var sources = new ScriptedDocumentSourceQuery(bookingRead, missingSource == DocumentSourceKind.Tour ? null : tour);
        var (handler, store, unitOfWork) = ContractDraftRequiredSourceTestData.CreateHandler(sources, tourData);
        var command = ContractDraftRequiredSourceTestData.CreateCommand(tourData.BookingId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expectedStatus);
        store.AddedLineages.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(expectedReason);
        audit.BookingId.ShouldBe(tourData.BookingId);
        audit.DocumentId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
    }

    [Theory]
    [InlineData("primary-name-missing", "primary-traveler-name")]
    [InlineData("primary-name-too-long", "primary-traveler-name")]
    [InlineData("primary-bike-unknown", "primary-traveler-bike-type")]
    [InlineData("companion-name-missing", "companion-traveler-1-name")]
    [InlineData("companion-name-too-long", "companion-traveler-1-name")]
    [InlineData("companion-bike-missing", "companion-traveler-1-bike-type")]
    [InlineData("tour-name-missing", "tour-name")]
    [InlineData("tour-name-too-long", "tour-name")]
    public async Task An_invalid_required_field_returns_a_validation_result_naming_only_that_field(string variation, string expectedField)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var oversized = PersonalDataMarker + new string('a', Math.Max(DocumentLimits.MaxTravelerNameLength, AdminDomainLimits.MaxNameLength));
        (booking, tour) = variation switch
        {
            "primary-name-missing" => (booking with { CustomerName = " " }, tour),
            "primary-name-too-long" => (booking with { CustomerName = oversized }, tour),
            "primary-bike-unknown" => (booking with { PrincipalBikeType = (BikeTypeDto)99 }, tour),
            "companion-name-missing" => (booking with { CompanionName = null }, tour),
            "companion-name-too-long" => (booking with { CompanionName = oversized }, tour),
            "companion-bike-missing" => (booking with { CompanionBikeType = null }, tour),
            "tour-name-missing" => (booking, tour with { Name = string.Empty }),
            "tour-name-too-long" => (booking, tour with { Name = oversized }),
            _ => throw new ArgumentOutOfRangeException(nameof(variation), variation, "Unsupported source variation."),
        };
        var (handler, store, unitOfWork) = ContractDraftRequiredSourceTestData.CreateHandler(new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour), tourData);
        var command = ContractDraftRequiredSourceTestData.CreateCommand(tourData.BookingId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var details = result.ErrorDetails.ShouldNotBeNull();
        var errors = details.ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBe([expectedField]);
        details.Detail.ShouldNotBeNull().ShouldNotContain(PersonalDataMarker, StringComparison.Ordinal);
        errors[expectedField].Any(message => message.Contains(PersonalDataMarker, StringComparison.Ordinal)).ShouldBeFalse();
        store.AddedLineages.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
    }

    [Theory]
    [InlineData(PaymentStatusDto.Unpaid, 0)]
    [InlineData(PaymentStatusDto.PartiallyPaid, 1200.5)]
    [InlineData(PaymentStatusDto.Paid, 1200.5)]
    [InlineData(PaymentStatusDto.Refunded, 1200.5)]
    public async Task Pricing_and_payment_state_are_bound_without_blocking_generation(PaymentStatusDto paymentStatus, double totalPrice)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData) with
        {
            PaymentStatus = paymentStatus,
            TotalPrice = (decimal)totalPrice,
        };
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var (handler, store, unitOfWork) = ContractDraftRequiredSourceTestData.CreateHandler(new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour), tourData);

        // Act
        var result = await handler.Handle(ContractDraftRequiredSourceTestData.CreateCommand(tourData.BookingId), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = store.AddedDocuments.ShouldHaveSingleItem();
        var price = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "total-price");
        price.IsEditable.ShouldBeFalse();
        price.Value.ShouldEndWith(((decimal)totalPrice).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var payment = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "payment-status");
        payment.IsEditable.ShouldBeFalse();
        payment.Value.ShouldBe(paymentStatus.ToString());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_booking_without_a_companion_requires_no_companion_fields()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed) with
        {
            CompanionName = null,
            CompanionBikeType = null,
        };
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var (handler, store, _) = ContractDraftRequiredSourceTestData.CreateHandler(new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour), tourData);

        // Act
        var result = await handler.Handle(ContractDraftRequiredSourceTestData.CreateCommand(tourData.BookingId), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        store.AddedDocuments.ShouldHaveSingleItem().Fields
            .ShouldNotContain(field => field.FieldId.StartsWith("companion-", StringComparison.Ordinal));
    }
}
