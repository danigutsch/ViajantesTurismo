using Index = ViajantesTurismo.Management.Web.Components.Pages.Catalog.Index;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Test data helpers for the catalog index page tests.</summary>
internal static class IndexPageTestsHelpers
{
    /// <summary>The published tour that the list tests look for.</summary>
    public static CatalogTourDto FirstPublicTour() => CreateTour("TOUR-1", "First Public Tour", "first-public-tour", isPublished: true);

    /// <summary>Builds published tours <c>TOUR-001</c> onwards, <paramref name="count" /> of them.</summary>
    public static CatalogTourDto[] CreateNumberedTours(int count) =>
        [.. Enumerable.Range(1, count).Select(index => CreateTour($"TOUR-{index:000}", $"Tour {index:000}", $"tour-{index:000}", isPublished: true))];

    /// <summary>The address that the column heading named <paramref name="heading" /> links to.</summary>
    public static string SortAddress(this IRenderedComponent<Index> cut, string heading) =>
        cut.FindAll("a.col-title").ShouldHaveSingleItem(link => link.TextContent.Trim() == heading).GetAttribute("href").ShouldNotBeNull();

    /// <summary>Renders the list and waits until it shows <paramref name="shown" />.</summary>
    public static IRenderedComponent<Index> RenderCatalogIndex(this BunitContext context, string shown)
    {
        var cut = context.Render<Index>();
        cut.WaitForState(() => cut.Markup.Contains(shown, StringComparison.Ordinal));
        return cut;
    }

    /// <summary>Builds a catalog tour DTO with derived text fields and the given publish state.</summary>
    public static CatalogTourDto CreateTour(string identifier, string title, string slug, bool isPublished)
    {
        return new CatalogTourDto
        {
            Id = Guid.CreateVersion7(),
            AdminTourId = Guid.CreateVersion7(),
            Identifier = identifier,
            Title = title,
            Slug = slug,
            Summary = $"Summary for {title}",
            Description = $"Description for {title}",
            Itinerary = $"Itinerary for {title}",
            SeoTitle = $"{title} SEO",
            SeoDescription = $"SEO description for {title}",
            IsPublished = isPublished,
            Version = 1,
            UpdatedAt = new DateTimeOffset(2026, 6, 25, 10, 30, 0, TimeSpan.Zero)
        };
    }
}
