using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>Opens the document details page.</summary>
internal static class DocumentDetailsPageActions
{
    /// <summary>Renders the details page of a document and waits for its heading.</summary>
    public static async Task<IRenderedComponent<Details>> OpenDocument(this BunitContext context, Guid documentId)
    {
        var cut = context.Render<Details>(parameters => parameters.Add(page => page.Id, documentId));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));
        return cut;
    }
}
