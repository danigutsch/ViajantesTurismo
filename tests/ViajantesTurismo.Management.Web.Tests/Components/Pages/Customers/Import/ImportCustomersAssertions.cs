using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Assertions about the customer import page.</summary>
internal static class ImportCustomersAssertions
{
    /// <summary>Waits until the page shows the failure copy without the text of the server.</summary>
    public static void ShouldShowFailureWithout(this IRenderedComponent<ImportCustomers> cut, string failureCopy, string serverText) =>
        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain(failureCopy, StringComparison.Ordinal);
            cut.Markup.ShouldNotContain(serverText, StringComparison.Ordinal);
        });
}
