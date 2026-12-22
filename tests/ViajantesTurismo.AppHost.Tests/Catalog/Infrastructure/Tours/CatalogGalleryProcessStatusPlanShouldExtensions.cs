namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Assertions on the plan of the Gallery status query.</summary>
internal static class CatalogGalleryProcessStatusPlanShouldExtensions
{
    /// <summary>Asserts that the plan chose both the outcome index and the retirement index.</summary>
    public static void ShouldUseBothStatusIndexes(this CatalogGalleryProcessStatusPlan plan)
    {
        plan.Json.ShouldContain(CatalogGalleryProcessStatusIndexFixture.OutcomeIndexName, StringComparison.Ordinal);
        plan.Json.ShouldContain(CatalogGalleryProcessStatusIndexFixture.RetirementIndexName, StringComparison.Ordinal);
    }
}
