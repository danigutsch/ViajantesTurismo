using ViajantesTurismo.Admin.Application.Idempotency;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Builds draft content for payment instruction documents.</summary>
internal static class PaymentInstructionContentFactory
{
    /// <summary>Creates draft content that holds no sensitive payment payload, only a placeholder field and branding.</summary>
    /// <remarks>Ordinary document fields contain no sensitive snapshot payload. Financial fields are rendered only from protected typed snapshots.</remarks>
    public static TravelDocumentDraft Create(FrozenPaymentInstruction terms, CapturedBranding branding, IReadOnlyList<Guid> travelerCustomerIds)
    {
        var source = ApplicationRequestFingerprint.Create(terms.BookingId.ToString("N"), terms.ScheduleId.ToString("N"), terms.AccountRevisionId.ToString("N"), terms.Reference, branding.Snapshot.Version);
        var field = new DocumentContentField("payment-instructions", "Payment details", "Generated from the protected approved schedule and verified recipient snapshot.", DocumentPrivacyClassification.Operational, IsEditable: false);
        return new TravelDocumentDraft(
            new DocumentOrigin(terms.BookingId, source, "payment-instructions", "1"),
            new DocumentContent("en", "Payment instructions", [new DocumentContentSection("Payment details", [field])], branding.Snapshot))
        {
            BrandingSourceRevision = branding.SourceRevision,
            TravelerCustomerIds = travelerCustomerIds
        };
    }
}
