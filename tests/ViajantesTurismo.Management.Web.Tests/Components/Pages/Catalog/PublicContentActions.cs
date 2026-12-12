using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Uses the content editor as an editor does.</summary>
internal static class PublicContentActions
{
    /// <summary>Renders the page and opens an entry of the list.</summary>
    public static async Task<IRenderedComponent<PublicContent>> Open(BunitContext context, string key)
    {
        var cut = context.Render<PublicContent>();
        await cut.WaitForAssertionAsync(() => cut.FindAll("button.list-group-item").ShouldNotBeEmpty());
        await cut.Find($"button.list-group-item:contains('{key}')").ClickAsync();
        return cut;
    }

    /// <summary>Types the values of an entry that has no stored version.</summary>
    public static async Task FillNewEntry(IRenderedComponent<PublicContent> cut, string key)
    {
        await cut.Find("#content-key").ChangeAsync(key);
        await cut.Find("#en-us-title").ChangeAsync("Welcome");
        await cut.Find("#en-us-body").ChangeAsync("Ride with us");
        await cut.Find("#pt-br-title").ChangeAsync("Bem-vindo");
        await cut.Find("#pt-br-body").ChangeAsync("Pedale conosco");
    }

    /// <summary>Types an English title and saves the form.</summary>
    public static async Task SaveTitle(IRenderedComponent<PublicContent> cut, string title)
    {
        await cut.Find("#en-us-title").ChangeAsync(title);
        await cut.Find("form").SubmitAsync();
    }
}
