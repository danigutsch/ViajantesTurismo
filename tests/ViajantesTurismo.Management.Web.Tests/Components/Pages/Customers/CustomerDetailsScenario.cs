using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Stores customers, tours and bookings in fake APIs and opens the customer details page.</summary>
internal sealed class CustomerDetailsScenario
{
    private readonly BunitContext context;

    /// <summary>Registers the services of the customer details page in the test context.</summary>
    public CustomerDetailsScenario(BunitContext context)
    {
        this.context = context;
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<ICustomersApiClient>(Customers);
        context.Services.AddSingleton<IBookingsApiClient>(Bookings);
        context.Services.AddSingleton<IToursApiClient>(Tours);
        context.Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    /// <summary>Gets the fake bookings API.</summary>
    public FakeBookingsApiClient Bookings { get; } = new();

    /// <summary>Gets the fake customers API.</summary>
    public FakeCustomersApiClient Customers { get; } = new();

    /// <summary>Gets the fake tours API.</summary>
    public FakeToursApiClient Tours { get; } = new();

    /// <summary>Stores the details of a customer and returns them.</summary>
    public CustomerDetailsDto Store(CustomerDetailsDto customer)
    {
        Customers.AddCustomerDetails(customer);
        return customer;
    }

    /// <summary>Stores a customer whose only social profiles are the given ones, and returns the customer.</summary>
    public CustomerDetailsDto StoreCustomerWithSocials(string? instagram = null, string? facebook = null) =>
        Store(BuildCustomerDetailsDto(contactInfo: new ContactInfoDto
        {
            Email = "test@example.com",
            Mobile = "+1234567890",
            Instagram = instagram,
            Facebook = facebook
        }));

    /// <summary>Stores a customer who can be booked on one stored tour.</summary>
    public (CustomerDetailsDto Customer, GetTourDto Tour) StoreBookableCustomer()
    {
        var customer = Store(BuildCustomerDetailsDto());
        var tour = BuildTourDto();
        Customers.AddCustomer(BuildCustomerDto(id: customer.Id));
        Tours.AddTour(tour);
        return (customer, tour);
    }

    /// <summary>Renders the details page of a customer without waiting for it.</summary>
    public IRenderedComponent<Details> Show(Guid customerId) =>
        context.Render<Details>(parameters => parameters.Add(page => page.Id, customerId));

    /// <summary>Renders the details page of a customer and waits for its heading.</summary>
    public IRenderedComponent<Details> Open(Guid customerId)
    {
        var cut = Show(customerId);
        cut.WaitForAssertion(() => cut.Find("h1"));
        return cut;
    }

    /// <summary>Renders the details page of a customer and waits until a booking can be added.</summary>
    public async Task<IRenderedComponent<Details>> OpenForBooking(Guid customerId)
    {
        var cut = Show(customerId);
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));
        return cut;
    }
}
