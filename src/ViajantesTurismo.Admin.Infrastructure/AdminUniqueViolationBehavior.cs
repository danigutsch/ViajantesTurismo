using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Answers an Admin command that lost the race for a unique value with the error of the violated rule, after its transaction has rolled back.</summary>
/// <typeparam name="TRequest">The Admin command.</typeparam>
/// <typeparam name="TResponse">The command result.</typeparam>
/// <param name="map">The errors of the unique rules.</param>
[PipelineOrder(PipelineStage.Transaction, Order = -90)]
public sealed class AdminUniqueViolationBehavior<TRequest, TResponse>(UniqueRuleMap? map = null) : UniqueViolationBehavior<TRequest, TResponse>(map)
    where TRequest : ICommand<TResponse>
    where TResponse : struct, IResultLike<TResponse>;
