using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Routing;
using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Catalog;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using BookingDetails = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Details;
using BookingEdit = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Edit;
using CatalogIndex = ViajantesTurismo.Management.Web.Components.Pages.Catalog.Index;
using CustomerEdit = ViajantesTurismo.Management.Web.Components.Pages.Customers.Edit;
using TourEdit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Blazor keeps the page instance when only the address values change, so each page must show what its new address names.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class ReusedPageTests : BunitContext
{
    private readonly FakeBookingsApiClient _bookings = new();
    private readonly FakeCatalogToursApiClient _catalog = new();
    private readonly FakeCustomersApiClient _customers = new();
    private readonly FakeToursApiClient _tours = new();

    public ReusedPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        this.SignInAsAdmin();
        Services.AddRouting();
        Services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource());
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<ICatalogToursApiClient>(_catalog);
        Services.AddSingleton<ICatalogPhotoCreditsApiClient>(new FakePhotoCreditsApiClient());
        Services.AddSingleton<ICustomersApiClient>(_customers);
        Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
        Services.AddSingleton<IToursApiClient>(_tours);
    }

    [Fact]
    public void The_booking_page_shows_the_booking_of_its_new_address()
    {
        // Arrange
        var (first, second) = _bookings.AddTwoNotedBookings();
        var cut = Render<BookingDetails>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("First booking notes", StringComparison.Ordinal));

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.ShouldShowInsteadOf("Second booking notes", "First booking notes");
    }

    [Fact]
    public async Task The_booking_form_drops_typed_text_when_its_address_names_another_booking()
    {
        // Arrange
        var (first, second) = _bookings.AddTwoNotedBookings();
        var cut = Render<BookingEdit>(parameters => parameters.Add(page => page.Id, first.Id));
        await cut.WaitForElement("#notes").ChangeAsync(new ChangeEventArgs { Value = "Typed for the first booking" });

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.ShouldShowInsteadOf("Second booking notes", "Typed for the first booking");
    }

    [Fact]
    public void The_customer_form_shows_the_customer_of_its_new_address()
    {
        // Arrange
        var first = BuildCustomerDetailsDto();
        var secondName = first.PersonalInfo with
        {
            FirstName = "Segunda"
        };
        var second = BuildCustomerDetailsDto(personalInfo: secondName);
        _customers.AddCustomerDetails(first);
        _customers.AddCustomerDetails(second);
        var cut = Render<CustomerEdit>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.WaitForElement("button:contains('Update Customer')");

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.WaitForAssertion(() => cut.Find("#firstName").GetAttribute("value").ShouldBe("Segunda"));
    }

    [Fact]
    public void The_tour_form_shows_the_tour_of_its_new_address()
    {
        // Arrange
        var first = BuildTourDto(identifier: "FIRST", name: "First tour");
        var second = BuildTourDto(identifier: "SECOND", name: "Second tour");
        _tours.AddTour(first);
        _tours.AddTour(second);
        var cut = Render<TourEdit>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.WaitForAssertion(() => cut.Find("#name").GetAttribute("value").ShouldBe("First tour"));

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.WaitForAssertion(() => cut.Find("#name").GetAttribute("value").ShouldBe("Second tour"));
    }

    [Fact]
    public void The_presentation_form_shows_the_tour_of_its_new_address()
    {
        // Arrange
        var first = IndexPageTestsHelpers.CreateTour("TOUR-1", "First tour", "first-tour", isPublished: false);
        var second = IndexPageTestsHelpers.CreateTour("TOUR-2", "Second tour", "second-tour", isPublished: false);
        _catalog.Tours = [first, second];
        var cut = Render<EditPresentation>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.WaitForAssertion(() => cut.Find("#title").GetAttribute("value").ShouldBe("First tour"));

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.WaitForAssertion(() => cut.Find("#title").GetAttribute("value").ShouldBe("Second tour"));
    }

    [Fact]
    public void The_photo_credits_page_lists_the_photos_of_its_new_address()
    {
        // Arrange
        _catalog.HasOnlyPhoto("First photo");
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("First photo", StringComparison.Ordinal));
        _catalog.HasOnlyPhoto("Second photo");

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.ShouldShowInsteadOf("Second photo", "First photo");
    }

    [Fact]
    public void The_description_review_opens_the_next_photo_of_its_new_address()
    {
        // Arrange
        _catalog.HasOnlyPhoto("First photo", requiresHumanReview: true);
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        cut.WaitForAssertion(() => cut.Find("#altText").GetAttribute("value").ShouldBe("First photo"));
        _catalog.HasOnlyPhoto("Second photo", requiresHumanReview: true);

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.WaitForAssertion(() => cut.Find("#altText").GetAttribute("value").ShouldBe("Second photo"));
    }

    [Fact]
    public void The_public_tour_list_returns_to_the_first_page_when_its_address_has_no_page()
    {
        // Arrange
        _catalog.Tours = IndexPageTestsHelpers.CreateNumberedTours(20);
        var navigation = this.GetNavigationManager();
        navigation.NavigateTo("/catalog/tours?page=2");
        var cut = Render<CatalogIndex>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("TOUR-011", StringComparison.Ordinal));

        // Act
        navigation.NavigateTo("/catalog/tours");

        // Assert
        cut.ShouldShowInsteadOf("TOUR-001", "TOUR-011");
    }

    [Fact]
    public void The_workflow_trace_searches_for_the_workflow_of_its_new_address()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this);
        var navigation = this.GetNavigationManager();
        navigation.NavigateTo("operations/workflows");
        var cut = Render<WorkflowTrace>();

        // Act
        navigation.NavigateTo($"operations/workflows?workflowId={WorkflowTraceScenario.Workflow}");

        // Assert
        cut.WaitForAssertion(() => cut.Find("section[aria-labelledby='workflow-saga-heading']").TextContent
            .ShouldContain(WorkflowTraceScenario.Workflow, StringComparison.Ordinal));
    }
}
