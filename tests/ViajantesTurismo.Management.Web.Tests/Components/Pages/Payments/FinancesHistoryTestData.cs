using System.Text.Json.Nodes;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Financial histories whose records have already been settled, withdrawn, reversed or flagged.</summary>
internal static class FinancesHistoryTestData
{
    /// <summary>The approved quote whose approval the closed history withdrew.</summary>
    public const string WithdrawnQuoteId = "00000008-1111-1111-1111-111111111111";

    /// <summary>
    /// Builds a history in which the approved quote was withdrawn, the first receipt was reversed, the approved refund
    /// was corrected, and a reviewer asked for changes on a quote, a reconciliation and a refund.
    /// </summary>
    public static string Closed()
    {
        var history = JsonNode.Parse(PaymentPageData.History).ShouldNotBeNull().AsObject();
        history["quotes"].ShouldNotBeNull()[0].ShouldNotBeNull()["approvalWithdrawn"] = true;
        history["receipts"].ShouldNotBeNull()[0].ShouldNotBeNull()["reversed"] = true;
        history["refunds"].ShouldNotBeNull()[1].ShouldNotBeNull()["corrected"] = true;
        var reviews = history["reviews"].ShouldNotBeNull().AsArray();
        foreach (var target in new[] { WithdrawnQuoteId, "00000013-1111-1111-1111-111111111111", "00000014-1111-1111-1111-111111111111" })
        {
            reviews.Add(new JsonObject
            {
                ["targetId"] = target,
                ["targetRevision"] = 1,
                ["reviewerId"] = "reviewer",
                ["reviewedAt"] = "2030-01-05T12:00:00Z",
                ["changesRequested"] = true,
            });
        }

        return history.ToJsonString();
    }
}
