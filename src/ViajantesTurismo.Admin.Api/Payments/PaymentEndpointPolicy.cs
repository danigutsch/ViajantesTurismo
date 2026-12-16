using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Idempotency;
using SharedKernel.Idempotency.AspNetCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Api.Payments;

/// <summary>Policy applied to payment workflow endpoint groups.</summary>
internal static class PaymentEndpointPolicy
{
    /// <summary>Parses the required operation key before a payment command is constructed.</summary>
    public static Result<IdempotencyKey> ReadIdempotencyKey(HttpContext context) =>
        IdempotencyKeyHeader.Create(context.Request.Headers.TryGetValue(IdempotencyKeyHeader.Name, out var values) ? values.ToString() : null);

    /// <summary>Disables caching and returns not found unless <c>Payments:Enabled</c> is true.</summary>
    public static RouteGroupBuilder WithPaymentWorkflowPolicy(this RouteGroupBuilder group)
    {
        group.WithNoStoreResponses();
        group.AddEndpointFilter(async (context, next) =>
        {
            var payments = context.HttpContext.RequestServices.GetRequiredService<PaymentOptions>();
            return payments.Enabled ? await next(context) : TypedResults.NotFound();
        });
        return group;
    }
}
