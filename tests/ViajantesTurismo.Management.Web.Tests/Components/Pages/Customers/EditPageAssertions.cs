using AngleSharp.Dom;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Assertions about the customer edit page.</summary>
internal static class EditPageAssertions
{
    /// <summary>Asserts that the first card with the title has every field and returns the card.</summary>
    public static IElement ShouldShowFieldsInCard(this IRenderedComponent<Edit> cut, string title, params string[] selectors)
    {
        var card = cut.FindAll(".card").First(candidate => candidate.TextContent.Contains(title, StringComparison.Ordinal));
        foreach (var selector in selectors)
        {
            card.QuerySelector(selector).ShouldNotBeNull();
        }

        return card;
    }

    /// <summary>Asserts that the drop-down offers exactly these options, in this order.</summary>
    public static void ShouldOfferOptions(this IRenderedComponent<Edit> cut, string selector, params string[] labels)
    {
        var options = cut.Find(selector).QuerySelectorAll("option");
        options.Length.ShouldBe(labels.Length);
        for (var index = 0; index < labels.Length; index++)
        {
            options[index].TextContent.ShouldContain(labels[index], StringComparison.Ordinal);
        }
    }
}
