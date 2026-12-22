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
        ImportCustomersDuplicateResolutionTestHelper.SeedConflictWithExistingCustomer(customers);
        customers.SetCommitImportResult(new ImportResultDto(1, 0));
        var cut = ImportCustomersPreviewTestHelper.GoToDuplicateResolution(this, CustomerImportCsvTestData.BuildCsvWithIncomingNames("a@example.com"));
        cut.Find("button[data-action='mixed']").Click();
        cut.WaitForAssertion(() => cut.FindAll("button[data-action='field-incoming']").ShouldNotBeEmpty());
        ImportCustomersTestDomHelper.FindFieldSourceButton(cut, "First Name", "incoming").Click();
        ImportCustomersTestDomHelper.FindFieldSourceButton(cut, "Last Name", "incoming").Click();

        // Act
        ImportCustomersTestDomHelper.FindFieldSourceButton(cut, "First Name", "existing").Click();
        cut.Find("button[data-action='confirm-import']").Click();
        cut.ShouldShowImported(1);

        // Assert
        var committed = ImportCustomersDuplicateResolutionTestHelper.ParseSingleDataRow(customers.LastCommitFileContent);
        committed["FirstName"].ShouldBe("ExistingFirst");
        committed["LastName"].ShouldBe("IncomingLast");
    }
}
