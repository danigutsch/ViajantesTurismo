using Microsoft.AspNetCore.Http;
using ViajantesTurismo.Public.Web.Components.Shared;

namespace ViajantesTurismo.Public.Web.Tests.Components.Shared;

[TestScope(TestScope.Unit)]
public sealed class GalleryPageLinksTests
{
    [Theory]
    [InlineData("/en/gallery", "Gallery", "Gallery pages", "Previous", "Next", "Page {0}")]
    [InlineData("/pt/gallery", "Galeria", "Páginas da galeria", "Anterior", "Próxima", "Página {0}")]
    public void Pager_and_heading_text_follow_the_page_language(
        string path, string heading, string pagerLabel, string previous, string next, string pageLabel)
    {
        // Arrange
        var links = new GalleryPageLinks(PublicPageCulture.FromPath(new PathString(path)));

        // Act
        var text = new[] { links.Heading, links.PagerLabel, links.Previous, links.Next, links.PageLabel };

        // Assert
        text.ShouldBe([heading, pagerLabel, previous, next, pageLabel]);
    }

    [Theory]
    [InlineData("/en/gallery", 1, "1 photo")]
    [InlineData("/en/gallery", 2, "2 photos")]
    [InlineData("/pt/gallery", 1, "1 foto")]
    [InlineData("/pt/gallery", 12, "12 fotos")]
    public void Photo_count_is_singular_only_for_one_photo(string path, int count, string expected)
    {
        // Arrange
        var links = new GalleryPageLinks(PublicPageCulture.FromPath(new PathString(path)));

        // Act
        var label = links.PhotoCount(count);

        // Assert
        label.ShouldBe(expected);
    }

    [Theory]
    [InlineData("/pt/gallery", "pt-br", null)]
    [InlineData("/pt/gallery", "en-US", "en-US")]
    [InlineData("/en/gallery", "EN-US", null)]
    [InlineData("/en/gallery", "pt-BR", "pt-BR")]
    public void Title_language_is_annotated_only_when_it_differs_from_the_page_language(string path, string language, string? expected)
    {
        // Arrange
        var links = new GalleryPageLinks(PublicPageCulture.FromPath(new PathString(path)));

        // Act
        var annotation = links.TitleLanguage(language);

        // Assert
        annotation.ShouldBe(expected);
    }

    [Theory]
    [InlineData("/pt/gallery", 1, "/pt/gallery/coastal%20ride")]
    [InlineData("/en/gallery", 3, "/en/gallery/coastal%20ride?page=3")]
    public void Album_links_are_localized_escaped_and_paged_after_the_first_page(string path, int page, string expected)
    {
        // Arrange
        var links = new GalleryPageLinks(PublicPageCulture.FromPath(new PathString(path)));

        // Act
        var link = links.Link(GalleryPageLinks.AlbumPath("coastal ride"), page);

        // Assert
        link.Value.ShouldBe(expected);
    }
}
