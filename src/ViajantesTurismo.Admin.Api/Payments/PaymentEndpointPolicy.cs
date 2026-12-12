using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Api.Payments;

/// <summary>Policy applied to payment workflow endpoint groups.</summary>
internal static class PaymentEndpointPolicy
{
    /// <summary>Parses the required operation key before a payment command is constructed.</summary>
    public static Result<IdempotencyKey> ReadIdempotencyKey(HttpContext context) =>
        IdempotencyKey.TryFrom(context.Request.Headers[ContractConstants.IdempotencyKeyHeaderName].ToString(), out var key)
            ? Result.Ok(key)
            : Result.Invalid<IdempotencyKey>(detail: "A valid Idempotency-Key is required.", field: ContractConstants.IdempotencyKeyHeaderName, message: "A valid Idempotency-Key is required.");

    /// <summary>Disables caching and returns not found unless <c>Payments:Enabled</c> is true.</summary>
    public static RouteGroupBuilder WithPaymentWorkflowPolicy(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            var payments = context.HttpContext.RequestServices.GetRequiredService<PaymentOptions>();
            return payments.Enabled ? await next(context) : TypedResults.NotFound();
        });
        return group;
    }
}
