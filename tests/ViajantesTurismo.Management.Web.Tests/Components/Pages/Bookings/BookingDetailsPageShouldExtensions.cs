using Details = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Details;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Assertions on the booking details page.</summary>
internal static class BookingDetailsPageShouldExtensions
{
    /// <summary>Asserts the page alerts that the contract draft could not be generated.</summary>
    public static void ShouldSayTheContractDraftCouldNotBeGenerated(this IRenderedComponent<Details> cut)
    {
        cut.Find("[role='alert']").TextContent.ShouldContain(
            "The contract draft could not be generated.",
            StringComparison.Ordinal);
    }

    /// <summary>Asserts exactly two generation requests were sent and each carried its own idempotency key.</summary>
    public static void ShouldHaveGeneratedTwiceWithDifferentKeys(this FakeDocumentsApiClient documents)
    {
        documents.GenerationKeys.Count.ShouldBe(2);
        documents.GenerationKeys[1].ShouldNotBe(documents.GenerationKeys[0]);
    }
}
