using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Drives the import page to its preview and duplicate resolution states in component tests.</summary>
internal static class ImportCustomersPreviewTestHelper
{
    /// <summary>Renders the import page, uploads the CSV, runs the preview and waits until Confirm Import is enabled.</summary>
    public static IRenderedComponent<ImportCustomers> GoToPreview(
        BunitContext context,
        string csvContent,
        string fileName = "customers.csv")
    {
        var cut = context.Render<ImportCustomers>();
        var file = InputFileContent.CreateFromText(csvContent, fileName);
        cut.FindComponent<InputFile>().UploadFiles(file);
        ImportCustomersTestDomHelper.WaitForEnabledButton(cut, "Preview");
        ImportCustomersTestDomHelper.FindButtonByText(cut, "Preview").Click();
        ImportCustomersTestDomHelper.WaitForEnabledButton(cut, "Confirm Import");
        return cut;
    }

    /// <summary>Confirms the import of the CSV and waits until the page asks to resolve the duplicates.</summary>
    public static IRenderedComponent<ImportCustomers> GoToDuplicateResolution(BunitContext context, string csvContent)
    {
        var cut = GoToPreview(context, csvContent);
        ImportCustomersTestDomHelper.FindButtonByText(cut, "Confirm Import").Click();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Resolve Duplicates", StringComparison.Ordinal));
        return cut;
    }
}
