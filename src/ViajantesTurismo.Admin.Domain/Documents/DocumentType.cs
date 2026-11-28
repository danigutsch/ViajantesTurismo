namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Identifies a generated travel document type.
/// </summary>
public enum DocumentType
{
    /// <summary>
    /// Customer-facing booking confirmation and service contract.
    /// </summary>
    BookingConfirmationContract = 0,

    /// <summary>Frozen payment instructions backed by approved financial terms and a verified recipient revision.</summary>
    PaymentInstructions = 1,

    /// <summary>Partner-facing tour operations briefing for one booking, without customer personal data.</summary>
    PartnerBriefing = 2,

    /// <summary>Tour presentation for prospective clients; it belongs to a tour, not a booking.</summary>
    TourPresentation = 3
}
