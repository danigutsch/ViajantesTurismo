using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Answers an Admin command that lost a race with a conflict, after its transaction has rolled back.</summary>
/// <typeparam name="TRequest">The Admin command.</typeparam>
/// <typeparam name="TResponse">The command result.</typeparam>
[PipelineOrder(PipelineStage.Transaction, Order = -100)]
public sealed class AdminConcurrencyConflictBehavior<TRequest, TResponse> : ConcurrencyConflictBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
    where TResponse : struct, IResultLike<TResponse>;
