using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>The outcome of reading the booking source for a contract document.</summary>
/// <param name="Result">The booking projection, or the safe source error.</param>
/// <param name="MissingSource">The unavailable source record, if any.</param>
public sealed record DocumentBookingSourceRead(Result<GetBookingDto> Result, DocumentSourceKind? MissingSource)
{
    /// <summary>Gets the audit reason for an unavailable booking source.</summary>
    public DocumentAuditReasonCode AuditReasonCode => MissingSource is DocumentSourceKind.PrimaryCustomer or DocumentSourceKind.CompanionCustomer
        ? DocumentAuditReasonCode.StateConflict
        : DocumentAuditReasonCode.BookingNotFound;

    /// <summary>Creates a successful read with the booking projection.</summary>
    public static DocumentBookingSourceRead Found(GetBookingDto booking) =>
        new(SharedKernel.Results.Result.Ok(booking), null);

    /// <summary>Creates a failed read for a booking that was not found.</summary>
    public static DocumentBookingSourceRead MissingBooking() =>
        new(BookingErrors.BookingNotFound().ConvertError<GetBookingDto>(), DocumentSourceKind.Booking);

    /// <summary>Creates a failed read for a booking whose primary customer was not found.</summary>
    public static DocumentBookingSourceRead MissingPrimaryCustomer() =>
        new(CustomerErrors.CustomerNotFound().ConvertError<GetBookingDto>(), DocumentSourceKind.PrimaryCustomer);

    /// <summary>Creates a failed read for a booking whose referenced companion was not found.</summary>
    public static DocumentBookingSourceRead MissingCompanionCustomer() =>
        new(CustomerErrors.CustomerNotFound().ConvertError<GetBookingDto>(), DocumentSourceKind.CompanionCustomer);
}
