using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportExistingCustomerLookupTests
{
    [Fact]
    public async Task Existing_customers_are_matched_by_email_in_input_order_and_unknown_or_blank_emails_match_nothing()
    {
        // Arrange
        var ana = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "ana@example.com"));
        var bia = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "bia@example.com"));
        var store = new FakeCustomerStore();
        store.Add(ana);
        store.Add(bia);
        var detector = new CustomerImportConflictDetector(store);

        // Act
        var matches = await detector.FindExistingCustomerIds(
            ["bia@example.com", "unknown@example.com", "   ", "  ANA@example.com "], TestContext.Current.CancellationToken);

        // Assert
        matches.ShouldBe([bia.Id, null, null, ana.Id]);
    }

    [Fact]
    public async Task No_emails_match_no_customers()
    {
        // Arrange
        var detector = new CustomerImportConflictDetector(new FakeCustomerStore());

        // Act
        var matches = await detector.FindExistingCustomerIds([], TestContext.Current.CancellationToken);

        // Assert
        matches.ShouldBeEmpty();
    }
}
