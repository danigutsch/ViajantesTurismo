namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Assertions on payment account label mappings.</summary>
internal static class PaymentLabelAssertions
{
    /// <summary>Asserts that the mapping rejects its <c>value</c> argument as an unknown payment account label.</summary>
    public static void ShouldRejectUnknownLabel(this Action map)
    {
        var error = map.ShouldThrow<ArgumentOutOfRangeException>();
        error.ParamName.ShouldBe("value");
        error.Message.ShouldStartWith("Unknown payment account label.", StringComparison.Ordinal);
    }
}
