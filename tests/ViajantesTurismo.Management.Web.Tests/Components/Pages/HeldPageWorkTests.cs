using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using TourAdd = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HeldPageWorkTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly FakeCustomersApiClient _customers = new();
    private readonly FakeToursApiClient _tours = new();

    public HeldPageWorkTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(HeldApi.Create<IDocumentsApiClient>(new FakeDocumentsApiClient(), _gate.Task));
        Services.AddSingleton(HeldApi.Create<ICustomersApiClient>(_customers, _gate.Task));
        Services.AddSingleton(HeldApi.Create<IToursApiClient>(_tours, _gate.Task));
        Services.AddSingleton<IBookingsApiClient>(new FakeBookingsApiClient());
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public void The_holds_overview_says_it_is_loading_until_the_first_page_arrives()
    {
        // Arrange
        // Act
        var cut = Render<Holds>();
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("No holds match this view.", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No holds match this view.", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void A_customer_answered_after_another_customer_was_opened_is_discarded()
    {
        // Arrange
        var first = BuildCustomerDetailsDto();
        var secondName = first.PersonalInfo with
        {
            FirstName = "SecondHeldCustomer"
        };
        var second = BuildCustomerDetailsDto(personalInfo: secondName);
        _customers.AddCustomerDetails(second);
        var cut = Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Act
        _gate.SetResult();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("SecondHeldCustomer", StringComparison.Ordinal));
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.Markup.ShouldContain("SecondHeldCustomer", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("not found", StringComparison.OrdinalIgnoreCase);
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_create_button_shows_progress_and_is_disabled_while_the_tour_is_being_created()
    {
        // Arrange
        var cut = Render<TourAdd>();
        await cut.InvokeAsync(() => cut.Find("input#identifier").Change("CUBA2024"));
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Cuba Adventure"));
        await cut.InvokeAsync(() => cut.Find("select#currency").Change("USD"));
        await cut.InvokeAsync(() => cut.Find("input#price").Change("1500"));
        await cut.InvokeAsync(() => cut.Find("input#singleRoom").Change("200"));
        await cut.InvokeAsync(() => cut.Find("input#regularBike").Change("50"));
        await cut.InvokeAsync(() => cut.Find("input#eBike").Change("100"));
        await cut.InvokeAsync(() => cut.Find("textarea#services").Change("Hotel\nBreakfast\nLunch"));
        await cut.InvokeAsync(() => cut.Find("input#minCustomers").Change("5"));
        await cut.InvokeAsync(() => cut.Find("input#maxCustomers").Change("15"));

        // Act
        var creating = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => cut.Find("button[type='submit']").TextContent.ShouldContain("Creating...", StringComparison.Ordinal));
        var disabledWhileCreating = cut.Find("button[type='submit']").HasAttribute("disabled");
        _gate.SetResult();
        await creating;

        // Assert
        disabledWhileCreating.ShouldBeTrue();
        _tours.CreateTourRequests.ShouldHaveSingleItem().Currency.ShouldBe("USD");
        cut.WaitForAssertion(() => cut.Find(".alert-success").TextContent.ShouldContain("Tour created successfully!", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Creating...", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tour_that_ends_before_it_starts_is_not_created()
    {
        // Arrange
        _gate.SetResult();
        var cut = Render<TourAdd>();
        await cut.InvokeAsync(() => cut.Find("input#identifier").Change("CUBA2024"));
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Cuba Adventure"));
        await cut.InvokeAsync(() => cut.Find("input#price").Change("1500"));
        await cut.InvokeAsync(() => cut.Find("input#singleRoom").Change("200"));
        await cut.InvokeAsync(() => cut.Find("input#regularBike").Change("50"));
        await cut.InvokeAsync(() => cut.Find("input#eBike").Change("100"));
        await cut.InvokeAsync(() => cut.Find("textarea#services").Change("Hotel\nBreakfast\nLunch"));
        await cut.InvokeAsync(() => cut.Find("input#minCustomers").Change("5"));
        await cut.InvokeAsync(() => cut.Find("input#maxCustomers").Change("15"));
        await cut.InvokeAsync(() => cut.Find("input#startDate").Change("2031-06-10"));
        await cut.InvokeAsync(() => cut.Find("input#endDate").Change("2031-06-01"));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.FindAll(".validation-message, ul.validation-errors").ShouldNotBeEmpty();
        cut.FindAll(".alert-success").ShouldBeEmpty();
        var page = await _tours.GetTourPage(1, default, false, Xunit.TestContext.Current.CancellationToken);
        page.Value.ShouldNotBeNull().Total.ShouldBe(0);
    }
}
