using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Details = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>The tour details page over fake tours, bookings and customers. The bUnit context owns its cleanup.</summary>
internal sealed class TourDetailsScenario
{
    private readonly BunitContext _context;

    /// <summary>Registers the fakes in the context.</summary>
    public TourDetailsScenario(BunitContext context)
    {
        _context = context;
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<IToursApiClient>(Tours);
        context.Services.AddSingleton<IBookingsApiClient>(Bookings);
        context.Services.AddSingleton<ICustomersApiClient>(Customers);
        context.Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    /// <summary>The stored tours.</summary>
    public FakeToursApiClient Tours { get; } = new();

    /// <summary>The stored bookings.</summary>
    public FakeBookingsApiClient Bookings { get; } = new();

    /// <summary>The stored customers.</summary>
    public FakeCustomersApiClient Customers { get; } = new();

    /// <summary>Renders the page of a tour identifier.</summary>
    public IRenderedComponent<Details> Render(Guid tourId) =>
        _context.Render<Details>(parameters => parameters.Add(page => page.Id, tourId));

    /// <summary>Stores the tour and renders its page.</summary>
    public IRenderedComponent<Details> Show(GetTourDto tour)
    {
        Tours.AddTour(tour);
        return Render(tour.Id);
    }
}
