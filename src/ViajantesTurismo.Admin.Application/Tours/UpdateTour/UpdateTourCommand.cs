using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tours.UpdateTour;

/// <summary>
/// Command to update an existing tour's details, schedule, pricing, and included services.
/// </summary>
/// <param name="TourId">The tour to update.</param>
/// <param name="IsExpectedVersion">Returns whether a stored version is the one that the caller edited.</param>
/// <param name="Identifier">The unique identifier.</param>
/// <param name="Name">The name.</param>
/// <param name="StartDate">The first day.</param>
/// <param name="EndDate">The last day.</param>
/// <param name="Price">The base price.</param>
/// <param name="SingleRoomSupplementPrice">The supplement for a single room.</param>
/// <param name="RegularBikePrice">The price of a regular bike.</param>
/// <param name="EBikePrice">The price of an e-bike.</param>
/// <param name="Currency">The ISO 4217 code of the prices.</param>
/// <param name="IncludedServices">The services in the price.</param>
/// <param name="MinCustomers">The smallest group.</param>
/// <param name="MaxCustomers">The largest group.</param>
public sealed record UpdateTourCommand(
    Guid TourId,
    Func<long, bool> IsExpectedVersion,
    string Identifier,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Price,
    decimal SingleRoomSupplementPrice,
    decimal RegularBikePrice,
    decimal EBikePrice,
    string Currency,
    IReadOnlyCollection<string> IncludedServices,
    int MinCustomers,
    int MaxCustomers) : ICommand<Result>;
