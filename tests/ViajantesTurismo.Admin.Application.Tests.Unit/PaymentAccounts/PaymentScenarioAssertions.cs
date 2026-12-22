namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Assertions on the booking finances of a payment scenario.</summary>
internal static class PaymentScenarioAssertions
{
    /// <summary>Asserts that no refund was drafted and the history is still at the given version.</summary>
    public static void ShouldHaveDraftedNoRefund(this PaymentScenario scenario, long version)
    {
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }
}
