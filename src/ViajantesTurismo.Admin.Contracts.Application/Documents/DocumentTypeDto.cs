namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Identifies the kind of a generated travel document.</summary>
public enum DocumentTypeDto
{
    /// <summary>Customer-facing booking confirmation and service contract.</summary>
    BookingConfirmationContract = 0,

    /// <summary>Frozen payment instructions.</summary>
    PaymentInstructions = 1,

    /// <summary>Partner-facing tour operations briefing for one booking.</summary>
    PartnerBriefing = 2,

    /// <summary>Tour presentation for prospective clients.</summary>
    TourPresentation = 3
}
