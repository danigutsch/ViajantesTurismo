using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Assertions about the customer import page.</summary>
internal static class ImportCustomersAssertions
{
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
}
