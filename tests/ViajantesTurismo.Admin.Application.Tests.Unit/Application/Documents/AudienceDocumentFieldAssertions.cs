using SharedKernel.DocumentWorkflow;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Named expectations about the fields of a partner briefing.</summary>
internal static class AudienceDocumentFieldAssertions
{
    /// <summary>Asserts the traveler, regular bike and e-bike counts a partner briefing states.</summary>
    public static void ShouldCountTravelers(this IReadOnlyList<DocumentContentField> fields, string travelers, string regularBikes, string eBikes)
    {
        fields.ShouldHaveSingleItem(field => field.Id == "traveler-count").Value.ShouldBe(travelers);
        fields.ShouldHaveSingleItem(field => field.Id == "regular-bike-count").Value.ShouldBe(regularBikes);
        fields.ShouldHaveSingleItem(field => field.Id == "e-bike-count").Value.ShouldBe(eBikes);
    }
}
