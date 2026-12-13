using SharedKernel.BuildingBlocks;
using SharedKernel.InputNormalization;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tours.UpdateTour;

/// <summary>
/// Handles the update of an existing tour with validation for uniqueness and business rules.
/// </summary>
public sealed class UpdateTourCommandHandler(
    ITourStore tourStore,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateTourCommand, Result>
{
    /// <summary>
    /// Handles the UpdateTourCommand and updates the tour if validation passes.
    /// </summary>
    /// <param name="command">The command containing the tour ID and updated values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result indicating success or validation errors.</returns>
    public async ValueTask<Result> Handle(UpdateTourCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var tour = await tourStore.GetById(command.TourId, ct);
        if (tour is null)
        {
            return TourErrors.TourNotFound();
        }

        if (!command.IsExpectedVersion(tour.Version))
        {
            return ConcurrencyConflictResults.Stale();
        }

        if (await tourStore.IdentifierExistsExcluding(StringSanitizer.Sanitize(command.Identifier), command.TourId, ct))
        {
            return TourErrors.IdentifierAlreadyExists();
        }

        var currency = Currency.Create(command.Currency);
        if (currency.IsFailure)
        {
            return currency.ConvertError();
        }

        var reviseResult = tour.Revise(new TourDefinition(
            command.Identifier,
            command.Name,
            command.StartDate,
            command.EndDate,
            command.Price,
            command.SingleRoomSupplementPrice,
            command.RegularBikePrice,
            command.EBikePrice,
            currency.Value,
            command.MinCustomers,
            command.MaxCustomers,
            command.IncludedServices));
        if (reviseResult.IsFailure)
        {
            return reviseResult;
        }

        await unitOfWork.SaveEntities(ct);

        return Result.Ok();
    }
}
