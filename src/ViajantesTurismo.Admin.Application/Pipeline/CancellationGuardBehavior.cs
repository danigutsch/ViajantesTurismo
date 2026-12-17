using SharedKernel.Mediator;

namespace ViajantesTurismo.Admin.Application.Pipeline;

/// <summary>
/// Rejects a command before any handler work when the caller has already cancelled the request. The SharedKernel base
/// does the check; this class places it first in the Admin command pipeline.
/// </summary>
/// <typeparam name="TRequest">The command type.</typeparam>
/// <typeparam name="TResponse">The command response type.</typeparam>
[PipelineOrder(PipelineStage.Validation, Order = 0)]
public sealed class CancellationGuardBehavior<TRequest, TResponse> : SharedKernel.Mediator.CancellationGuardBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>;
