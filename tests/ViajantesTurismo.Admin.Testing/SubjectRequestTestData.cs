using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Testing;

/// <summary>Creates synthetic data-subject request cases and linked records.</summary>
public static class SubjectRequestTestData
{
    /// <summary>The synthetic subject of the sole or first Admin.</summary>
    public const string AdminId = "admin-0001";

    /// <summary>The synthetic subject of a second staff member.</summary>
    public const string SecondId = "staff-0002";

    /// <summary>Gets the fixed decision instant.</summary>
    public static DateTimeOffset Now { get; } = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Opens a case for a new synthetic subject.</summary>
    /// <param name="kind">The requested right.</param>
    /// <param name="subjectCustomerId">The subject, or a new identifier.</param>
    /// <returns>The case awaiting verification.</returns>
    public static SubjectRequestCase Opened(SubjectRequestKind kind, Guid? subjectCustomerId = null) =>
        SubjectRequestCase.Open(
            Guid.CreateVersion7(), kind, subjectCustomerId ?? Guid.CreateVersion7(), "case-1", Now.AddDays(-1), AdminId, Now).Value;

    /// <summary>Opens and verifies a case for a new synthetic subject.</summary>
    /// <param name="kind">The requested right.</param>
    /// <param name="subjectCustomerId">The subject, or a new identifier.</param>
    /// <returns>The verified case.</returns>
    public static SubjectRequestCase Verified(SubjectRequestKind kind, Guid? subjectCustomerId = null)
    {
        var subjectCase = Opened(kind, subjectCustomerId);
        if (subjectCase.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-1", AdminId, Now).IsFailure)
        {
            throw new InvalidOperationException("The synthetic case could not be verified.");
        }

        return subjectCase;
    }

    /// <summary>Creates a linked document revision.</summary>
    /// <param name="lineageId">The lineage.</param>
    /// <param name="status">The revision status.</param>
    /// <param name="finalizedAt">When it was finalized, or <see langword="null" />.</param>
    /// <param name="bookingId">The source booking, or a new identifier.</param>
    /// <returns>The record.</returns>
    public static SubjectDocumentRecord Document(Guid lineageId, DocumentLifecycleStatus status, DateTimeOffset? finalizedAt, Guid? bookingId = null) =>
        new(
            Guid.CreateVersion7(),
            lineageId,
            bookingId ?? Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            status,
            1,
            new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            finalizedAt);

    /// <summary>Creates a linked booking.</summary>
    /// <param name="status">The booking status.</param>
    /// <param name="isPrincipal">Whether the subject is the principal traveller.</param>
    /// <param name="hasNotes">Whether the booking holds notes.</param>
    /// <param name="hasFinancialRecords">Whether the booking holds financial records.</param>
    /// <returns>The record.</returns>
    public static SubjectBookingRecord Booking(BookingStatus status, bool isPrincipal = true, bool hasNotes = false, bool hasFinancialRecords = false) =>
        new(Guid.CreateVersion7(), status, isPrincipal, hasNotes, hasFinancialRecords);
}
