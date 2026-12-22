using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Assertions about the customer import page.</summary>
internal static class ImportCustomersAssertions
{
    private const string CanceledStatus = "Canceled: customers.csv. Confirm the import to retry.";

    /// <summary>Asserts that the Preview button is disabled.</summary>
    public static void ShouldHavePreviewDisabled(this IRenderedComponent<ImportCustomers> cut) =>
        ImportCustomersTestDomHelper.FindButtonByText(cut, "Preview").HasAttribute("disabled").ShouldBeTrue();

    /// <summary>Asserts that the Preview button is enabled.</summary>
    public static void ShouldHavePreviewEnabled(this IRenderedComponent<ImportCustomers> cut) =>
        ImportCustomersTestDomHelper.FindButtonByText(cut, "Preview").HasAttribute("disabled").ShouldBeFalse();

    /// <summary>Waits until the page shows the failure copy without the text of the server.</summary>
    public static void ShouldShowFailureWithout(this IRenderedComponent<ImportCustomers> cut, string failureCopy, string serverText) =>
        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain(failureCopy, StringComparison.Ordinal);
            cut.Markup.ShouldNotContain(serverText, StringComparison.Ordinal);
        });

    /// <summary>Asserts that the upload is reported as canceled and no error alert replaced that status.</summary>
    public static void ShouldShowOnlyTheCanceledStatus(this IRenderedComponent<ImportCustomers> cut)
    {
        cut.Find("[data-upload-status]").TextContent.ShouldBe(CanceledStatus);
        cut.FindAll(".alert-danger").ShouldBeEmpty();
    }

    /// <summary>Asserts that the upload is reported as canceled and the page does not show <paramref name="serverText" />.</summary>
    public static void ShouldShowTheCanceledStatusWithout(this IRenderedComponent<ImportCustomers> cut, string serverText)
    {
        cut.Find("[data-upload-status]").TextContent.ShouldBe(CanceledStatus);
        cut.Markup.ShouldNotContain(serverText, StringComparison.Ordinal);
    }

    /// <summary>Waits until the page says <paramref name="count" /> customers were imported.</summary>
    public static void ShouldShowImported(this IRenderedComponent<ImportCustomers> cut, int count) =>
        cut.WaitForAssertion(() => cut.Markup.ShouldContain($"{count} customer(s) imported successfully", StringComparison.Ordinal));
}
