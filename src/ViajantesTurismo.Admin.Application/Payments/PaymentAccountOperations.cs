using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Shares account loading and staged encrypted persistence across lifecycle commands.</summary>
public sealed class PaymentAccountOperations(IPaymentAccountStore store, PaymentCommandIdempotency idempotency)
{
    /// <summary>Applies one revision-preconditioned domain mutation inside the command's transaction.</summary>
    public async ValueTask<Result<Guid>> Change(Guid id, string scope, IdempotencyKey key, string fingerprint, Func<PaymentAccount, Task<Result>> mutate, CancellationToken ct) =>
        await idempotency.Execute(scope, key, fingerprint, async () =>
        {
            var account = await store.GetById(id, ct);
            if (account is null)
            {
                return Result.NotFound(detail: "Payment account not found.").ConvertError<Guid>();
            }
            var result = await mutate(account);
            if (result.IsFailure)
            {
                return result.ConvertError<Guid>();
            }
            store.Save(account);
            return Result.Ok(account.Id);
        }, ct);
}
