using SharedKernel.BuildingBlocks;
using SharedKernel.InputNormalization;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tours.CreateTour;

/// <summary>
/// Handles the creation of a new tour with application-level validation.
/// </summary>
public sealed class CreateTourCommandHandler(
    ITourStore tourStore,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateTourCommand, Result<Guid>>
{
    /// <summary>
    /// Handles the CreateTourCommand and returns the ID of the created tour.
    /// </summary>
    /// <param name="command">The command containing tour data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing the tour ID if successful, or validation errors.</returns>
    public async ValueTask<Result<Guid>> Handle(CreateTourCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await tourStore.GetById(command.TourId, ct) is not null)
        {
            return CreationErrors.AlreadyCreated().ConvertError<Guid>();
        }

        if (await tourStore.IdentifierExists(StringSanitizer.Sanitize(command.Identifier), ct))
        {
            return TourErrors.IdentifierAlreadyExists().ConvertError<Guid>();
        }

        var currencyResult = Currency.Create(command.Currency);
        if (currencyResult.IsFailure)
        {
            return currencyResult.ConvertError<Currency, Guid>();
        }

        var currency = currencyResult.Value;

        var tourResult = Tour.Create(command.TourId, new TourDefinition(
            command.Identifier,
            command.Name,
            new TourScheduleDefinition(command.StartDate, command.EndDate),
            new TourPricingDefinition(
                command.Price,
                command.SingleRoomSupplementPrice,
                command.RegularBikePrice,
                command.EBikePrice,
                currency),
            new TourCapacityDefinition(command.MinCustomers, command.MaxCustomers),
            [.. command.IncludedServices]));

        if (!tourResult.IsSuccess)
        {
            return tourResult.ConvertError<Tour, Guid>();
        }

        tourStore.Add(tourResult.Value);
        await unitOfWork.SaveEntities(ct);

        return Result.Ok(tourResult.Value.Id);
    }
}
