using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Runs a payment change once per operation key and saves it with its answer in the command's transaction.</summary>
/// <param name="runner">Claims the operation key and repeats the stored answer.</param>
/// <param name="unitOfWork">Saves the change.</param>
public sealed class PaymentCommandIdempotency(IdempotentCommandRunner runner, IUnitOfWork unitOfWork)
{
    /// <summary>Repeats the answer of an identical completed operation, or runs and saves the change.</summary>
    public async ValueTask<Result<Guid>> Execute(string scope, IdempotencyKey key, string fingerprint, Func<Task<Result<Guid>>> mutate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        if (key == default)
        {
            return Result.Invalid(detail: "A valid Idempotency-Key is required.", field: ContractConstants.IdempotencyKeyHeaderName, message: "A valid Idempotency-Key is required.").ConvertError<Guid>();
        }

        var operation = new IdempotencyOperation(IdempotencyScope.From(scope), key);
        return await runner.Execute(operation, fingerprint, retentionOwner: null, _ => ChangeAndSave(mutate, ct), ct);
    }

    private async ValueTask<Result<Guid>> ChangeAndSave(Func<Task<Result<Guid>>> mutate, CancellationToken ct)
    {
        var result = await mutate();
        if (result.IsSuccess)
        {
            await Save(ct);
        }

        return result;
    }

    // The change checked the booking and its documents before the save, so a refusal here means that they changed in between.
    private async Task Save(CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveEntities(ct);
        }
        catch (DocumentRevisionConflictException exception)
        {
            throw new ConcurrencyConflictException(exception);
        }
        catch (DocumentBookingEligibilityConflictException exception)
        {
            throw new ConcurrencyConflictException(exception);
        }
    }
}
