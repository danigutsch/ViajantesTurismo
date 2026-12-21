using SharedKernel.HttpClients;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Expectations on what the two delivery pages reported.</summary>
internal static class DeliveryPageOutcomesShouldExtensions
{
    /// <summary>Expects both pages to report the kind.</summary>
    public static void ShouldBothBeOfKind(this DeliveryPageOutcomes pages, HttpOutcomeKind kind) =>
        new[] { pages.Transport.Kind, pages.Outbox.Kind }.ShouldBe([kind, kind]);

    /// <summary>Expects both pages to either carry a value or carry none.</summary>
    public static void ShouldBothHaveValue(this DeliveryPageOutcomes pages, bool hasValue) =>
        new[] { pages.Transport.Value is not null, pages.Outbox.Value is not null }.ShouldBe([hasValue, hasValue]);

    /// <summary>Expects both pages to report the kind, and to carry a value exactly when the kind is a success.</summary>
    public static void ShouldBothReport(this DeliveryPageOutcomes pages, HttpOutcomeKind kind)
    {
        pages.ShouldBothBeOfKind(kind);
        pages.ShouldBothHaveValue(kind == HttpOutcomeKind.Succeeded);
    }

    /// <summary>Expects both pages to be malformed and to carry no value.</summary>
    public static void ShouldBothBeMalformed(this DeliveryPageOutcomes pages)
    {
        pages.ShouldBothBeOfKind(HttpOutcomeKind.MalformedBody);
        pages.Transport.Value.ShouldBeNull();
        pages.Outbox.Value.ShouldBeNull();
    }
}
