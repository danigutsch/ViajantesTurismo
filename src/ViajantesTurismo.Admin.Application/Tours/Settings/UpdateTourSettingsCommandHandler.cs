using SharedKernel.BuildingBlocks;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tours.Settings;

/// <summary>Stores the company-wide choices for new tours, creating them on the first change.</summary>
public sealed class UpdateTourSettingsCommandHandler(ITourSettingsStore store, IUnitOfWork unitOfWork) : ICommandHandler<UpdateTourSettingsCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(UpdateTourSettingsCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var currency = Currency.Create(command.DefaultCurrency);
        if (currency.IsFailure)
        {
            return TourErrors.InvalidDefaultCurrency();
        }

        var settings = await store.GetSettings(ct);
        if (settings is null)
        {
            settings = TourSettings.Create();
            store.Add(settings);
        }

        var chosen = settings.ChooseDefaultCurrency(currency.Value);
        if (chosen.IsFailure)
        {
            return chosen;
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
