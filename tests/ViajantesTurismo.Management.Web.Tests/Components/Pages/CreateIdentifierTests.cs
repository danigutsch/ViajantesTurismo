using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;
using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using StaffDirectory = ViajantesTurismo.Management.Web.Components.Pages.Staff.StaffDirectory;
using TourDetails = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Every form that creates a record sends one identifier for all its submits, and a new form sends a new one.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CreateIdentifierTests : BunitContext
{
    private static readonly HttpOutcome Unavailable = HttpOutcomeMapper.Status(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.ServiceUnavailable);

    private readonly FakeToursApiClient tours = new();
    private readonly FakeBookingsApiClient bookings = new();
    private readonly FakeCustomersApiClient customers = new();
    private readonly CustomerCreationState customerState = new();

    public CreateIdentifierTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<IToursApiClient>(tours);
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<ICustomersApiClient>(customers);
        Services.AddSingleton(customerState);
    }

    [Fact]
    public async Task A_tour_form_sent_again_keeps_its_identifier()
    {
        // Arrange
        tours.SetCreateTourOutcome(Unavailable);
        var cut = Render<Add>();

        // Act
        await CreateFormActions.SubmitTour(cut);
        await CreateFormActions.SubmitTour(cut);

        // Assert
        tours.CreateTourRequests.ShouldHaveCount(2);
        tours.CreateTourRequests[0].Id.ShouldNotBe(Guid.Empty);
        tours.CreateTourRequests[1].Id.ShouldBe(tours.CreateTourRequests[0].Id);
    }

    [Fact]
    public async Task Creating_another_tour_sends_a_new_identifier()
    {
        // Arrange
        var cut = Render<Add>();
        await CreateFormActions.SubmitTour(cut);
        await cut.Find("button:contains('Create Another Tour')").ClickAsync();

        // Act
        await CreateFormActions.SubmitTour(cut);

        // Assert
        tours.CreateTourRequests.ShouldHaveCount(2);
        tours.CreateTourRequests[1].Id.ShouldNotBe(tours.CreateTourRequests[0].Id);
    }

    [Fact]
    public async Task A_customer_review_sent_again_keeps_its_identifier_until_the_wizard_restarts()
    {
        // Arrange
        CustomerCreationStateTestHelper.SeedCompletedState(customerState);
        customers.SetCreateCustomerOutcome(Unavailable);
        var cut = Render<Review>();

        // Act
        await cut.Find("button:contains('Create Customer')").ClickAsync();
        await cut.Find("button:contains('Create Customer')").ClickAsync();
        customerState.Reset();

        // Assert
        customers.CreateCustomerRequests.ShouldHaveCount(2);
        customers.CreateCustomerRequests[0].Id.ShouldNotBe(Guid.Empty);
        customers.CreateCustomerRequests[1].Id.ShouldBe(customers.CreateCustomerRequests[0].Id);
        customerState.CustomerId.ShouldNotBe(customers.CreateCustomerRequests[0].Id);
    }

    [Fact]
    public async Task A_booking_form_of_a_customer_sent_again_keeps_its_identifier_and_a_new_form_gets_a_new_one()
    {
        // Arrange
        var customer = BuildCustomerDetailsDto();
        var tour = BuildTourDto();
        customers.AddCustomerDetails(customer);
        customers.AddCustomer(BuildCustomerDto(id: customer.Id));
        tours.AddTour(tour);
        bookings.SetCreateBookingOutcome(Unavailable);
        var cut = Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, customer.Id));
        await cut.WaitForElement("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<CustomerBookingCreateForm>();
        await form.Find("#tourId").ChangeAsync(tour.Id.ToString());
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;

        // Act
        await form.Find("form").SubmitAsync();
        await form.Find("form").SubmitAsync();
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await cut.Find("button:contains('Add Booking')").ClickAsync();
        var nextId = cut.FindComponent<CustomerBookingCreateForm>().Instance.Model.NewBookingId;

        // Assert
        bookings.CreateBookingRequests.ShouldHaveCount(2);
        bookings.CreateBookingRequests[0].Id.ShouldNotBe(Guid.Empty);
        bookings.CreateBookingRequests[1].Id.ShouldBe(bookings.CreateBookingRequests[0].Id);
        nextId.ShouldNotBe(bookings.CreateBookingRequests[0].Id);
    }

    [Fact]
    public async Task A_booking_form_of_a_tour_sent_again_keeps_its_identifier()
    {
        // Arrange
        var tour = BuildTourDto();
        var customer = BuildCustomerDto();
        tours.AddTour(tour);
        customers.AddCustomer(customer);
        bookings.SetCreateBookingOutcome(Unavailable);
        var cut = Render<TourDetails>(parameters => parameters.Add(page => page.Id, tour.Id));
        await cut.WaitForElement("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customer.Id;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;

        // Act
        await form.Find("form").SubmitAsync();
        await form.Find("form").SubmitAsync();

        // Assert
        bookings.CreateBookingRequests.ShouldHaveCount(2);
        bookings.CreateBookingRequests[0].Id.ShouldNotBe(Guid.Empty);
        bookings.CreateBookingRequests[1].Id.ShouldBe(bookings.CreateBookingRequests[0].Id);
    }

    [Fact]
    public async Task A_staff_form_sent_again_keeps_its_identifier_and_the_next_member_gets_a_new_one()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        scenario.ChangeStatus = HttpStatusCode.ServiceUnavailable;
        var cut = Render<StaffDirectory>();
        await cut.WaitForElement("#staff-subject").ChangeAsync("staff-0002");
        await cut.Find("#staff-name").ChangeAsync("Bruno");

        // Act
        await cut.Find("form").SubmitAsync();
        scenario.ChangeStatus = null;
        await cut.Find("form").SubmitAsync();
        await cut.WaitForElement("#staff-subject").ChangeAsync("staff-0003");
        await cut.Find("#staff-name").ChangeAsync("Carla");
        await cut.Find("form").SubmitAsync();

        // Assert
        scenario.RegisteredIds.ShouldHaveCount(3);
        scenario.RegisteredIds.ShouldNotContain(Guid.Empty);
        scenario.RegisteredIds[1].ShouldBe(scenario.RegisteredIds[0]);
        scenario.RegisteredIds[2].ShouldNotBe(scenario.RegisteredIds[0]);
    }

    [Fact]
    public async Task A_hold_release_sent_again_keeps_its_identifier_and_a_reopened_dialog_gets_a_new_one()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);
        var documents = new FakeDocumentsApiClient();
        documents.AddDocument(document);
        var hold = DocumentHoldTestData.Create();
        documents.Holds.Add(hold);
        documents.ReleaseHoldFailure = HttpOutcomeKind.TransportFailure;
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documents);
        SetRendererInfo(new RendererInfo("Server", true));
        var cut = HoldPageActions.Render(this, document.Id);

        // Act
        await HoldPageActions.RequestRelease(cut, hold.Id);
        await cut.Find("[role='dialog'] form").SubmitAsync();
        await cut.Find("[role='dialog'] button:contains('Cancel')").ClickAsync();
        await HoldPageActions.RequestRelease(cut, hold.Id);

        // Assert
        documents.ReleasedHolds.ShouldHaveCount(3);
        documents.ReleasedHolds[0].Dto.Id.ShouldNotBe(Guid.Empty);
        documents.ReleasedHolds[1].Dto.Id.ShouldBe(documents.ReleasedHolds[0].Dto.Id);
        documents.ReleasedHolds[2].Dto.Id.ShouldNotBe(documents.ReleasedHolds[0].Dto.Id);
    }
}
