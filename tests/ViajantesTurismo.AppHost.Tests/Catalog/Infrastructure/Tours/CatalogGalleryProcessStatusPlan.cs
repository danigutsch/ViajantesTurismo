namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>The plan that PostgreSQL ran for the Gallery status query.</summary>
/// <param name="Json">The plan as JSON text.</param>
/// <param name="FilteredEventRows">The number of event rows that the plan read and then removed by filter.</param>
internal sealed record CatalogGalleryProcessStatusPlan(string Json, long FilteredEventRows);
