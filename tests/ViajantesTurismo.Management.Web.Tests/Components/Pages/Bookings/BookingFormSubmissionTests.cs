using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingFormSubmissionTests : BunitContext
{
    private readonly FakeCustomersApiClient customersApi = new();

    public BookingFormSubmissionTests()
    {
        Services.AddSingleton<ICustomersApiClient>(customersApi);
        Services.AddSingleton<IToursApiClient>(new FakeToursApiClient());
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public async Task An_incomplete_new_booking_is_handed_to_the_invalid_submission_callback()
    {
        // Arrange
        var model = new BookingFormModel();
        var validSubmissions = 0;
        EditContext? rejected = null;
        var cut = Render<BookingCreateForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, EventCallback.Factory.Create<BookingFormModel>(this, _ => validSubmissions++))
            .Add(form => form.OnInvalidSubmit, EventCallback.Factory.Create<EditContext>(this, context => rejected = context)));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        validSubmissions.ShouldBe(0);
        var context = rejected.ShouldNotBeNull();
        context.ShouldBeSameAs(cut.Instance.EditContext);
        context.GetValidationMessages().ToArray().ShouldContain("Customer is required");
    }

    [Fact]
    public async Task Clearing_the_customer_keeps_the_bike_already_chosen()
    {
        // Arrange
        var customer = BuildCustomerDto(firstName: "Principal", lastName: "Rider", bikeType: BikeTypeDto.EBike);
        customersApi.AddCustomer(customer);
        var model = new BookingFormModel();
        var cut = Render<BookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.FindAll("#customerId option").Count.ShouldBe(2));
        await cut.Find("#customerId").ChangeAsync(new ChangeEventArgs { Value = customer.Id.ToString() });
        var bikeAfterChoice = model.PrincipalBikeType;

        // Act
        await cut.Find("#customerId").ChangeAsync(new ChangeEventArgs { Value = string.Empty });

        // Assert
        bikeAfterChoice.ShouldBe(BikeTypeDto.EBike);
        model.CustomerId.ShouldBeNull();
        model.PrincipalBikeType.ShouldBe(BikeTypeDto.EBike);
    }

    [Fact]
    public async Task Choosing_the_companion_as_the_customer_removes_them_as_companion()
    {
        // Arrange
        var customer = BuildCustomerDto(firstName: "Shared", lastName: "Rider", bikeType: BikeTypeDto.Regular);
        customersApi.AddCustomer(customer);
        var model = new BookingFormModel { CompanionId = customer.Id, CompanionBikeType = BikeTypeDto.EBike };
        var cut = Render<BookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.FindAll("#customerId option").Count.ShouldBe(2));

        // Act
        await cut.Find("#customerId").ChangeAsync(new ChangeEventArgs { Value = customer.Id.ToString() });

        // Assert
        model.CustomerId.ShouldBe(customer.Id);
        model.CompanionId.ShouldBeNull();
        model.CompanionBikeType.ShouldBeNull();
    }

    [Fact]
    public async Task A_complete_booking_edit_is_submitted_with_its_model()
    {
        // Arrange
        var model = new BookingFormModel { TourId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), PrincipalBikeType = BikeTypeDto.Regular };
        BookingFormModel? submitted = null;
        var cut = Render<BookingEditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, EventCallback.Factory.Create<BookingFormModel>(this, value => submitted = value)));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        submitted.ShouldBeSameAs(model);
    }

    [Fact]
    public async Task A_complete_customer_booking_edit_is_submitted_with_its_model()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var model = new BookingFormModel { TourId = Guid.NewGuid(), CustomerId = customerId, PrincipalBikeType = BikeTypeDto.EBike };
        BookingFormModel? submitted = null;
        var cut = Render<CustomerBookingEditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.CurrentCustomerId, customerId)
            .Add(form => form.OnValidSubmit, EventCallback.Factory.Create<BookingFormModel>(this, value => submitted = value)));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        submitted.ShouldBeSameAs(model);
    }

    [Theory]
    [InlineData(typeof(BookingEditForm))]
    [InlineData(typeof(CustomerBookingEditForm))]
    public async Task An_incomplete_booking_edit_is_not_submitted(Type form)
    {
        // Arrange
        var model = new BookingFormModel();
        var submissions = 0;
        var callback = EventCallback.Factory.Create<BookingFormModel>(this, _ => submissions++);
        var cut = form == typeof(BookingEditForm)
            ? Render<BookingEditForm>(parameters => parameters.Add(edit => edit.Model, model).Add(edit => edit.OnValidSubmit, callback)).Find("form")
            : Render<CustomerBookingEditForm>(parameters => parameters.Add(edit => edit.Model, model).Add(edit => edit.OnValidSubmit, callback)).Find("form");

        // Act
        await cut.SubmitAsync();

        // Assert
        submissions.ShouldBe(0);
    }
}
