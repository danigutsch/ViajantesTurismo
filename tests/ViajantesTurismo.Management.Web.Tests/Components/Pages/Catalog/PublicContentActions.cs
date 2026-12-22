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

    /// <summary>Renders the editor over an API with no entries, ready for a new one.</summary>
    public static IRenderedComponent<PublicContent> RenderEmptyEditor(this BunitContext context)
    {
        var cut = context.Render<PublicContent>();
        cut.WaitForState(() => cut.Markup.Contains("No public content entries yet", StringComparison.Ordinal));
        return cut;
    }

    /// <summary>Renders the editor with the only listed entry, <paramref name="key" />, loaded into the form.</summary>
    public static IRenderedComponent<PublicContent> RenderEditorWithEntry(this BunitContext context, string key)
    {
        var cut = context.Render<PublicContent>();
        cut.WaitForState(() => cut.Markup.Contains(key, StringComparison.Ordinal));
        cut.Find("button.list-group-item").Click();
        cut.WaitForState(() => cut.Find("#content-key").GetAttribute("value") == key);
        return cut;
    }

    /// <summary>Types the English title and body.</summary>
    public static void EnterEnglish(this IRenderedComponent<PublicContent> cut, string title = "Welcome")
    {
        cut.Find("#en-us-title").Change(title);
        cut.Find("#en-us-body").Change("Ride with us");
    }

    /// <summary>Types the Portuguese title and body.</summary>
    public static void EnterPortuguese(this IRenderedComponent<PublicContent> cut)
    {
        cut.Find("#pt-br-title").Change("Bem-vindo");
        cut.Find("#pt-br-body").Change("Pedale conosco");
    }

    /// <summary>Types the key and both languages of a new entry.</summary>
    public static void EnterCompleteEntry(this IRenderedComponent<PublicContent> cut, string englishTitle = "Welcome")
    {
        cut.Find("#content-key").Change("home.hero");
        cut.EnterEnglish(englishTitle);
        cut.EnterPortuguese();
    }
}
