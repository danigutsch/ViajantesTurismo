using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Seeds a real instruction revision with a long review history and a known latest decision.</summary>
internal static class PaymentInstructionReviewScenario
{
    /// <summary>Identifies the newest review by insertion sequence.</summary>
    internal const string LatestReviewer = "latest-reviewer";

    /// <summary>Creates a protected instruction and adds reviews with a distinct last decision.</summary>
    internal static async Task<(Guid BookingId, Guid InstructionId)> Seed(PostgreSqlPaymentScenario scenario, int reviewCount, CancellationToken ct)
    {
        var now = scenario.Clock.GetUtcNow();
        var draft = PaymentInstructionDraftScenario.Create(now, withCompanion: false);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);
        var result = await session.Send(draft.Generation("review-load-instruction"), ct);
        result.IsSuccess.ShouldBeTrue();

        var earlierReviews = Enumerable.Range(1, reviewCount - 1).Select(index =>
            new PaymentInstructionAuditMetadata(result.Value, 1, $"reviewer-{index:D4}", now,
                PaymentInstructionAuditOperation.ReviewAccepted, FinancialReason.ReviewAccepted, false));
        await session.SeedInstructionAudits(draft.BookingId, earlierReviews, ct);
        await session.SeedInstructionAudits(draft.BookingId,
            [new PaymentInstructionAuditMetadata(result.Value, 1, LatestReviewer, now.AddMinutes(-1),
                PaymentInstructionAuditOperation.ReviewChangesRequested, FinancialReason.ReviewChangesRequested, false)], ct);
        return (draft.BookingId, result.Value);
    }
}
