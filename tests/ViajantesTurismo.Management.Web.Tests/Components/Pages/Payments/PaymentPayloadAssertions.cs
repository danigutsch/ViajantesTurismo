using System.Text.Json;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Assertions about the JSON payloads that the payment pages submit.</summary>
internal static class PaymentPayloadAssertions
{
    /// <summary>Asserts that the payload carries the changes-requested flag when it is a review, and the confirmed flag otherwise.</summary>
    public static void ShouldCarryTheDecisionFlag(this JsonDocument payload, bool isReview)
    {
        if (isReview)
        {
            payload.RootElement.GetProperty("changesRequested").GetBoolean().ShouldBeTrue();
        }
        else
        {
            payload.RootElement.GetProperty("confirmed").GetBoolean().ShouldBeTrue();
        }
    }

    /// <summary>Asserts that the payload carries the long value under the property.</summary>
    public static void ShouldPin(this JsonDocument payload, string property, long expected) =>
        payload.RootElement.GetProperty(property).GetInt64().ShouldBe(expected);

    /// <summary>Asserts that the payload does not submit an approval confirmation.</summary>
    public static void ShouldNotCarryConfirmation(this JsonDocument payload) =>
        payload.RootElement.TryGetProperty("confirmed", out _).ShouldBeFalse();
}
