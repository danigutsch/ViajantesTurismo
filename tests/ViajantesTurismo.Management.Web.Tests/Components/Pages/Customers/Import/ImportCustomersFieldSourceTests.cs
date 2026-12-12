using SharedKernel.Blazor;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class ImportCustomersFieldSourceTests : BunitContext
{
    [Fact]
    public void A_field_switched_to_the_incoming_value_and_back_commits_the_existing_value()
    {
        // Arrange
        var customers = new FakeCustomersApiClient();
        Services.AddUiFailureReporting();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICustomersApiClient>(customers);
        customers.SetImportCustomersResult(new ImportResultDto(0, 0, [new ImportConflictDto("a@example.com")]));
        customers.SetCommitImportResult(new ImportResultDto(1, 0));
        ImportCustomersDuplicateResolutionTestHelper.SeedExistingCustomer(customers, "a@example.com", "ExistingFirst", "ExistingLast");
        var cut = ImportCustomersPreviewTestHelper.GoToPreview(this, CustomerImportCsvTestData.BuildCsvWithOverrides(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["FirstName"] = "IncomingFirst",
            ["LastName"] = "IncomingLast",
            ["Email"] = "a@example.com",
        }));
        ImportCustomersTestDomHelper.FindButtonByText(cut, "Confirm Import").Click();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Resolve Duplicates", StringComparison.Ordinal));
        cut.Find("button[data-action='mixed']").Click();
        cut.WaitForAssertion(() => cut.FindAll("button[data-action='field-incoming']").ShouldNotBeEmpty());
        const string rows = "table.table.table-sm.mb-0 tbody tr";
        ImportCustomersTestDomHelper.FindRowContainingText(cut, rows, "First Name").QuerySelector("button[data-action='field-incoming']").ShouldNotBeNull().Click();
        ImportCustomersTestDomHelper.FindRowContainingText(cut, rows, "Last Name").QuerySelector("button[data-action='field-incoming']").ShouldNotBeNull().Click();

        // Act
        ImportCustomersTestDomHelper.FindRowContainingText(cut, rows, "First Name").QuerySelector("button[data-action='field-existing']").ShouldNotBeNull().Click();
        cut.Find("button[data-action='confirm-import']").Click();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("1 customer(s) imported successfully", StringComparison.Ordinal));

        // Assert
        var committed = ImportCustomersDuplicateResolutionTestHelper.ParseSingleDataRow(customers.LastCommitFileContent);
        committed["FirstName"].ShouldBe("ExistingFirst");
        committed["LastName"].ShouldBe("IncomingLast");
    }
}
