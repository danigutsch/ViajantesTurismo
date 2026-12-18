using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class CustomerFieldAccessQueryTests
{
    private static readonly CustomerOptions Maria = new(
        FirstName: "Maria", LastName: "Silva", Email: "maria.silva@example.test", Mobile: "+351912345678", Nationality: "Portuguese");

    [Fact]
    [TestScope(TestScope.Component)]
    public async Task A_full_page_carries_the_contact_details_and_the_nationality()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        await scenario.AddCustomer(EntityBuilders.BuildCustomer(Maria), ct);

        // Act
        var page = await scenario.QueryService.GetCustomerPage(null, CustomerPageSort.Name, descending: false, CustomerFieldAccess.Full, ct);

        // Assert
        page.FieldsMasked.ShouldBeFalse();
        var row = page.Items.ShouldHaveSingleItem();
        (row.FirstName, row.LastName).ShouldBe(("Maria", "Silva"));
        row.Email.ShouldBe("maria.silva@example.test");
        row.Mobile.ShouldBe("+351912345678");
        row.Nationality.ShouldBe("Portuguese");
    }

    [Fact]
    [TestScope(TestScope.Component)]
    public async Task A_masked_page_carries_the_names_only_and_says_so()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        await scenario.AddCustomer(EntityBuilders.BuildCustomer(Maria), ct);

        // Act
        var page = await scenario.QueryService.GetCustomerPage(null, CustomerPageSort.Name, descending: false, CustomerFieldAccess.Masked, ct);

        // Assert
        page.FieldsMasked.ShouldBeTrue();
        page.Total.ShouldBe(1);
        var row = page.Items.ShouldHaveSingleItem();
        (row.FirstName, row.LastName).ShouldBe(("Maria", "Silva"));
        (row.Email, row.Mobile, row.Nationality).ShouldBe((null, null, null));
    }

    [Theory]
    [InlineData(CustomerPageSort.Email)]
    [InlineData(CustomerPageSort.Nationality)]
    [TestScope(TestScope.Component)]
    public async Task A_masked_page_refuses_to_order_by_a_field_it_hides(CustomerPageSort sort)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        Func<Task> read = () => scenario.QueryService.GetCustomerPage(null, sort, descending: false, CustomerFieldAccess.Masked, ct);

        // Act
        var failure = await read.ShouldThrow<ArgumentException>();

        // Assert
        failure.Message.ShouldContain("cannot sort by a field that it hides", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CustomerFieldAccess.Full, "maria.silva@example.test")]
    [InlineData(CustomerFieldAccess.Masked, null)]
    [TestScope(TestScope.Component)]
    public async Task A_choice_carries_the_email_address_only_for_full_access(CustomerFieldAccess access, string? expectedEmail)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        await scenario.AddCustomer(EntityBuilders.BuildCustomer(Maria), ct);

        // Act
        var choices = await scenario.QueryService.SearchCustomerOptions(new CustomerOptionSearchDto(null, 10), access, ct);

        // Assert
        choices.Total.ShouldBe(1);
        var choice = choices.Items.ShouldHaveSingleItem();
        (choice.FirstName, choice.LastName).ShouldBe(("Maria", "Silva"));
        choice.Email.ShouldBe(expectedEmail);
    }
}
