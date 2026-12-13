using System.Net;
using System.Text;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Unit)]
public sealed class ImportCustomersConflictDetailTests
{
    private const string ConflictEmail = "existing@example.com";

    [Fact]
    public async Task Optional_details_of_the_existing_customer_are_offered_for_comparison()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var companionId = Guid.NewGuid();
        var details = ImportCustomersConflictLoaderTestHelper.BuildCustomerDetails(customerId, ConflictEmail, "ExistingLast");
        var customersApi = new FakeCustomersApiClient();
        customersApi.AddCustomer(new GetCustomerDto
        {
            Id = customerId,
            FirstName = "ExistingFirst",
            LastName = "ExistingLast",
            Email = ConflictEmail,
            Mobile = "+551111111111",
            Nationality = "Brazilian",
            BikeType = BikeTypeDto.Regular,
        });
        customersApi.AddCustomerDetails(details with
        {
            ContactInfo = details.ContactInfo with
            {
                Instagram = "@existing",
                Facebook = "facebook.com/existing"
            },
            Address = details.Address with
            {
                Complement = "Apt 12"
            },
            AccommodationPreferences = details.AccommodationPreferences with
            {
                CompanionId = companionId
            },
            MedicalInfo = details.MedicalInfo with
            {
                Allergies = "Peanuts",
                AdditionalInfo = "Carries medication"
            },
        });
        var file = Encoding.UTF8.GetBytes(CustomerImportCsvTestData.AllCanonicalHeaders + "\n" + CustomerImportCsvTestData.BuildCsvRow(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [CustomerImportFieldNames.Email] = ConflictEmail }));

        // Act
        var states = await ImportCustomersConflictLoader.LoadConflictStates(
            customersApi, [new ImportConflictDto(ConflictEmail)], file, Xunit.TestContext.Current.CancellationToken);

        // Assert
        var state = states.ShouldHaveSingleItem();
        state.GetExistingValue(CustomerImportFieldNames.Instagram).ShouldBe("@existing");
        state.GetExistingValue(CustomerImportFieldNames.Facebook).ShouldBe("facebook.com/existing");
        state.GetExistingValue(CustomerImportFieldNames.Complement).ShouldBe("Apt 12");
        state.GetExistingValue(CustomerImportFieldNames.Neighborhood).ShouldBe("Centro");
        state.GetExistingValue(CustomerImportFieldNames.CompanionId).ShouldBe(companionId.ToString());
        state.GetExistingValue(CustomerImportFieldNames.Allergies).ShouldBe("Peanuts");
        state.GetExistingValue(CustomerImportFieldNames.AdditionalInfo).ShouldBe("Carries medication");
    }

    [Fact]
    public async Task Conflicts_are_not_shown_when_the_existing_customer_cannot_be_read()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var customersApi = new FakeCustomersApiClient();
        customersApi.AddCustomer(new GetCustomerDto
        {
            Id = customerId,
            FirstName = "ExistingFirst",
            LastName = "ExistingLast",
            Email = ConflictEmail,
            Mobile = "+551111111111",
            Nationality = "Brazilian",
            BikeType = BikeTypeDto.Regular,
        });
        customersApi.SetGetCustomerByIdOutcome(
            HttpOutcomeMapper.Status<CustomerDetailsDto>(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.InternalServerError));
        var file = Encoding.UTF8.GetBytes(CustomerImportCsvTestData.AllCanonicalHeaders + "\n" + CustomerImportCsvTestData.BuildCsvRow(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [CustomerImportFieldNames.Email] = ConflictEmail }));

        // Act
        var act = async () => await ImportCustomersConflictLoader.LoadConflictStates(
            customersApi, [new ImportConflictDto(ConflictEmail)], file, Xunit.TestContext.Current.CancellationToken);

        // Assert
        await act.ShouldThrow<InvalidOperationException>();
    }
}
