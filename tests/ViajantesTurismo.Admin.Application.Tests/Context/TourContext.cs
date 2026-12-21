using JetBrains.Annotations;
using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Context;

[UsedImplicitly]
public sealed class TourContext
{
    public required string Identifier
    {
        get; set;
    }
    public required string Name
    {
        get; set;
    }
    public required DateTime StartDate
    {
        get; set;
    }
    public required DateTime EndDate
    {
        get; set;
    }
    public required decimal BasePrice
    {
        get; set;
    }
    public required decimal SingleRoomSupplementPrice
    {
        get; set;
    }
    public required decimal RegularBikePrice
    {
        get; set;
    }
    public required decimal EBikePrice
    {
        get; set;
    }
    public ICollection<string> IncludedServices { get; } = [];
    public required Tour Tour
    {
        get; set;
    }

    public Result<Tour>? CreationResult
    {
        get; set;
    }
    public Result? CapacityUpdateResult
    {
        get; set;
    }
    public Result? UpdateResult
    {
        get; set;
    }

    public FakeTourStore TourStore { get; } = new();
    public FakeUnitOfWork UnitOfWork { get; } = new();
    public FakeTimeProvider TimeProvider { get; } = new(new DateTimeOffset(2026, 6, 22, 12, 30, 0, TimeSpan.Zero));
    public CreateTourCommandHandler CreateTourCommandHandler => new(TourStore, UnitOfWork);
    public DeleteTourCommandHandler DeleteTourCommandHandler => new(TourStore, UnitOfWork);
    public UpdateTourCommandHandler UpdateTourCommandHandler => new(TourStore, UnitOfWork);
    public Result<Guid>? CommandResult
    {
        get; set;
    }
    public Result? DeleteResult
    {
        get; set;
    }

    /// <summary>Gets the booking date every scenario books on.</summary>
    public static DateTime BookedAt { get; } = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Starting state: tour details that pass every creation rule; a step overrides only what its case changes.</summary>
    public void HaveValidDetails()
    {
        var start = System.TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(1);

        Identifier = "TEST2024";
        Name = "Test Tour";
        StartDate = start;
        EndDate = start.AddDays(7);
        BasePrice = 2000.00m;
        SingleRoomSupplementPrice = 500.00m;
        RegularBikePrice = 100.00m;
        EBikePrice = 200.00m;
    }

    /// <summary>Starting state: a tour that the store already holds.</summary>
    public void HaveStoredTour(TourOptions? options = null)
    {
        Tour = EntityBuilders.BuildTour(options);
        TourStore.AddExistingTour(Tour);
    }

    /// <summary>Starting state: a tour priced in euros, as the payment rules require.</summary>
    public void HaveEurTour() =>
        Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));

    /// <summary>Creates a tour from the current details; without listed services it offers hotel and breakfast.</summary>
    public Result<Tour> CreateFromDetails(int minCustomers = 4, int maxCustomers = 12) =>
        Tour.Create(Guid.CreateVersion7(), new TourDefinition(
            Identifier,
            Name,
            DateOnly.FromDateTime(StartDate),
            DateOnly.FromDateTime(EndDate),
            BasePrice,
            SingleRoomSupplementPrice,
            RegularBikePrice,
            EBikePrice,
            Currency.Usd,
            minCustomers,
            maxCustomers,
            IncludedServices.Count > 0 ? [.. IncludedServices] : ["Hotel", "Breakfast"]));

    /// <summary>Stores a creation result and, when it succeeded, makes the new tour the current one.</summary>
    public void RecordCreation(Result<Tour> result)
    {
        CreationResult = result;

        if (result.IsSuccess)
        {
            Tour = result.Value;
        }
    }

    /// <summary>Adds a booking to the current tour.</summary>
    public Result<Booking> AddBooking(TourBookingRequest request) => Tour.AddBooking(Guid.CreateVersion7(), request, BookedAt);

    /// <summary>Sends an update that changes only the identifier and name of the current tour.</summary>
    public async ValueTask<Result> UpdateDetails(string identifier, string name) =>
        await SendUpdate(identifier, name, [.. Tour.IncludedServices]);

    /// <summary>Sends an update that changes only the included services of the current tour.</summary>
    public async ValueTask<Result> UpdateIncludedServices(IReadOnlyCollection<string> services) =>
        await SendUpdate(Tour.Identifier, Tour.Name, services);

    private async ValueTask<Result> SendUpdate(string identifier, string name, IReadOnlyCollection<string> services) =>
        await UpdateTourCommandHandler.Handle(
            new UpdateTourCommand(
                Tour.Id,
                static _ => true,
                identifier,
                name,
                Tour.Schedule.StartDate,
                Tour.Schedule.EndDate,
                Tour.Pricing.BasePrice,
                Tour.Pricing.SingleRoomSupplementPrice,
                Tour.Pricing.RegularBikePrice,
                Tour.Pricing.EBikePrice,
                Tour.Pricing.Currency.Code,
                services,
                Tour.Capacity.MinCustomers,
                Tour.Capacity.MaxCustomers),
            CancellationToken.None);
}
