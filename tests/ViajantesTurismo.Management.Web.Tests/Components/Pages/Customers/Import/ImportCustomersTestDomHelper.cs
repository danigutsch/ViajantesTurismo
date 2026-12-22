using AngleSharp.Dom;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>DOM lookup helpers for import page component tests.</summary>
internal static class ImportCustomersTestDomHelper
{
    /// <summary>Finds the single button whose whitespace-normalized text equals the given text.</summary>
    internal static IElement FindButtonByText(IRenderedComponent<ImportCustomers> cut, string buttonText)
    {
        return cut.FindAll("button")
            .Single(button => string.Equals(NormalizeText(button.TextContent), buttonText, StringComparison.Ordinal));
    }

    /// <summary>Waits until the button with the given text is not disabled.</summary>
    internal static void WaitForEnabledButton(IRenderedComponent<ImportCustomers> cut, string buttonText)
    {
        cut.WaitForAssertion(() => FindButtonByText(cut, buttonText).HasAttribute("disabled").ShouldBeFalse());
    }

    /// <summary>Finds the button with the action in the duplicate resolution row of the email.</summary>
    internal static IElement FindResolutionButton(IRenderedComponent<ImportCustomers> cut, string email, string action)
    {
        return FindRowContainingText(cut, ".duplicate-resolution-table tbody tr", email)
            .QuerySelector($"button[data-action='{action}']").ShouldNotBeNull();
    }

    /// <summary>Finds the button that takes the field labeled <paramref name="fieldLabel" /> from the incoming file or from the existing customer in the mixed decision; <paramref name="source" /> is incoming or existing.</summary>
    internal static IElement FindFieldSourceButton(IRenderedComponent<ImportCustomers> cut, string fieldLabel, string source)
    {
        return FindRowContainingText(cut, "table.table.table-sm.mb-0 tbody tr", fieldLabel)
            .QuerySelector($"button[data-action='field-{source}']").ShouldNotBeNull();
    }

    /// <summary>Finds the single element matching the selector whose normalized text contains the given text, ignoring case.</summary>
    internal static IElement FindRowContainingText(IRenderedComponent<ImportCustomers> cut, string selector, string text)
    {
        return cut.FindAll(selector)
            .Single(row => NormalizeText(row.TextContent).Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeText(string? text)
    {
        return string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
