using SharedKernel.BuildingBlocks;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Answers a create that lost the race for its own identifier with the already-created conflict, after its transaction has rolled back.</summary>
/// <typeparam name="TRequest">The Admin command.</typeparam>
/// <typeparam name="TResponse">The command result.</typeparam>
[PipelineOrder(PipelineStage.Transaction, Order = -90)]
public sealed class AlreadyCreatedBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
    where TResponse : struct, IResultLike<TResponse>
{
    /// <inheritdoc />
    public async ValueTask<TResponse> Handle(TRequest request, RequestHandlerContinuation<TResponse> next, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            return await next();
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == CallerSentIds.Rule)
        {
            return TResponse.Conflict(CreationErrors.AlreadyCreatedDetail);
        }
    }
}
