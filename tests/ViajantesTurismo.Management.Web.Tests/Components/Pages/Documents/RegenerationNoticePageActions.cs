using AngleSharp.Dom;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>Element lookups for the regeneration notice of the document details page.</summary>
internal static class RegenerationNoticePageActions
{
    /// <summary>The selector of the notice: a status region labelled by its heading.</summary>
    public const string Notice = "[role='status'][aria-labelledby='regeneration-required-heading']";

    /// <summary>Finds the single regenerate action inside the notice.</summary>
    public static IElement RegenerateButton(IRenderedComponent<Details> cut) =>
        cut.FindAll($"{Notice} button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Regenerate document");

    /// <summary>Finds the single Finalize action button.</summary>
    public static IElement FinalizeButton(IRenderedComponent<Details> cut) =>
        cut.FindAll("[aria-label='Document actions'] button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Finalize");
}
