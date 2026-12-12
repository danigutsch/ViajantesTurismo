using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Rewrites a stored payment instruction snapshot into each <see cref="InstructionSnapshotTamper" /> shape.</summary>
internal static class InstructionSnapshotTampering
{
    /// <summary>Rewrites the snapshot of the given instruction under its own protection key.</summary>
    public static async Task Apply(PaymentTestSession session, Guid documentId, InstructionSnapshotTamper tamper, CancellationToken ct) =>
        await session.RewriteInstructionSnapshot(
            documentId,
            state => Rewrite(state, tamper),
            tamper == InstructionSnapshotTamper.RowAtOtherRevision ? row => row.Revision++ : null,
            ct);

    private static PaymentInstructionSnapshotState? Rewrite(PaymentInstructionSnapshotState state, InstructionSnapshotTamper tamper) =>
        tamper switch
        {
            InstructionSnapshotTamper.MissingState => null,
            InstructionSnapshotTamper.UnsupportedSchemaVersion => state with { SchemaVersion = 2 },
            InstructionSnapshotTamper.OtherDocument => state with { DocumentId = Guid.CreateVersion7() },
            InstructionSnapshotTamper.OtherRevision => state with { Revision = state.Revision + 1 },
            InstructionSnapshotTamper.MissingTerms => state with { Terms = null! },
            InstructionSnapshotTamper.MissingRecipient => state with { Recipient = null! },
            InstructionSnapshotTamper.TermsForOtherBooking => state with { Terms = state.Terms with { BookingId = Guid.CreateVersion7() } },
            InstructionSnapshotTamper.TermsForOtherAccount => state with { Terms = state.Terms with { AccountId = Guid.CreateVersion7() } },
            InstructionSnapshotTamper.TermsForOtherAccountRevision =>
                state with
                {
                    Terms = state.Terms with
                    {
                        AccountRevisionId = Guid.CreateVersion7()
                    }
                },
            InstructionSnapshotTamper.RowAtOtherRevision => state with { Revision = state.Revision + 1 },
            InstructionSnapshotTamper.BlankCreator => state with { CreatedBy = " " },
            InstructionSnapshotTamper.OverlongCreator => state with { CreatedBy = new string('a', 257) },
            InstructionSnapshotTamper.CreatedAtDiffersFromTerms => state with { CreatedAt = state.CreatedAt.AddSeconds(1) },
            InstructionSnapshotTamper.CreatedAtDiffersFromDocument => state with
            {
                CreatedAt = state.CreatedAt.AddSeconds(1),
                Terms = state.Terms with
                {
                    CreatedAt = state.Terms.CreatedAt.AddSeconds(1)
                }
            },
            InstructionSnapshotTamper.InvalidTerms => state with { Terms = state.Terms with { Reference = " " } },
            InstructionSnapshotTamper.InvalidRecipient => state with { Recipient = state.Recipient with { RecipientName = " " } },
            InstructionSnapshotTamper.RecipientInOtherCurrency =>
                state with
                {
                    Recipient = state.Recipient with
                    {
                        SettlementCurrency = Currency.Usd
                    }
                },
            _ => throw new ArgumentOutOfRangeException(nameof(tamper), tamper, null),
        };
}
