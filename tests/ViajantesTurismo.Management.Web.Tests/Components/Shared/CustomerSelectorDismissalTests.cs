using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CustomerSelectorDismissalTests : BunitContext
{
    private static readonly TimeSpan ItemClickGrace = TimeSpan.FromMilliseconds(200);
    private readonly ManualTimeProvider _clock = new();

    public CustomerSelectorDismissalTests()
    {
        Services.AddSingleton<TimeProvider>(_clock);
    }

    [Fact]
    public async Task Leaving_the_search_field_closes_the_choices_once_the_click_grace_elapses()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));
        await cut.Find("input.form-control").FocusAsync();
        var leaving = cut.Find("input.form-control").BlurAsync();
        var openMenusDuringGrace = cut.FindAll(".dropdown-menu").Count;

        // Act
        _clock.Advance(ItemClickGrace);
        await leaving.WaitAsync(TimeSpan.FromSeconds(1), Xunit.TestContext.Current.CancellationToken);

        // Assert
        openMenusDuringGrace.ShouldBe(1);
        cut.FindAll(".dropdown-menu").ShouldBeEmpty();
    }

    [Fact]
    public async Task Returning_to_the_search_field_within_the_click_grace_keeps_the_choices_open()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));
        await cut.Find("input.form-control").FocusAsync();
        var leaving = cut.Find("input.form-control").BlurAsync();

        // Act
        await cut.Find("input.form-control").FocusAsync();
        _clock.Advance(ItemClickGrace);
        await leaving.WaitAsync(TimeSpan.FromSeconds(1), Xunit.TestContext.Current.CancellationToken);

        // Assert
        cut.FindAll(".dropdown-menu").Count.ShouldBe(1);
    }

    [Fact]
    public async Task Removing_the_selector_during_the_click_grace_cancels_the_pending_close()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));
        await cut.Find("input.form-control").FocusAsync();
        var leaving = cut.Find("input.form-control").BlurAsync();
        var scheduledDuringGrace = _clock.ScheduledTimerCount;

        // Act
        await DisposeComponentsAsync();
        await leaving.WaitAsync(TimeSpan.FromSeconds(1), Xunit.TestContext.Current.CancellationToken);

        // Assert
        scheduledDuringGrace.ShouldBe(1);
        _clock.ScheduledTimerCount.ShouldBe(0);
    }

    [Fact]
    public void A_stored_customer_missing_from_the_choices_shows_no_selection_badge()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = Guid.NewGuid();

        // Act
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));

        // Assert
        cut.FindAll(".badge.bg-primary").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_open_search_without_text_shows_no_empty_result_notice()
    {
        // Arrange
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, [])
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));

        // Act
        await cut.Find("input.form-control").FocusAsync();

        // Assert
        cut.FindAll(".dropdown-menu").ShouldBeEmpty();
        cut.Markup.ShouldNotContain("No customers found", StringComparison.Ordinal);
    }
}
