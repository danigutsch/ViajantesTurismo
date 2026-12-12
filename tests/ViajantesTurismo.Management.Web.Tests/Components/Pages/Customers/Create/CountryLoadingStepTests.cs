using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class CountryLoadingStepTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CountryLoadingStepTests()
    {
        Services.AddSingleton(new CustomerCreationState());
        Services.AddSingleton(HeldApi.Create<ICountryService>(new FakeCountryService(), _gate.Task));
    }

    [Fact]
    public void The_identification_step_shows_a_placeholder_until_the_country_list_arrives()
    {
        // Arrange
        // Act
        var cut = Render<Identification>();
        var whileLoading = cut.Markup;
        var selectorsWhileLoading = cut.FindAll("#idNationality").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading countries...", StringComparison.Ordinal);
        selectorsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.FindAll("#idNationality").Count.ShouldBe(1));
        cut.Markup.ShouldNotContain("Loading countries...", StringComparison.Ordinal);
    }

    [Fact]
    public void The_address_step_shows_a_placeholder_until_the_country_list_arrives()
    {
        // Arrange
        // Act
        var cut = Render<Address>();
        var whileLoading = cut.Markup;
        var selectorsWhileLoading = cut.FindAll("#country").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading countries...", StringComparison.Ordinal);
        selectorsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.FindAll("#country").Count.ShouldBe(1));
        cut.Markup.ShouldNotContain("Loading countries...", StringComparison.Ordinal);
    }
}
