using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Records every dispatched request and answers each one with the same result status.</summary>
/// <param name="status">The status of every answer.</param>
internal sealed class FixedOutcomeSender(ResultStatus status) : ISender
{
    private readonly List<object> requests = [];

    /// <summary>Gets the requests received so far, in order.</summary>
    public IReadOnlyList<object> Requests => requests;

    /// <summary>Gets the identifier a successful identifier-returning request answers with.</summary>
    public Guid ResultId { get; init; } = Guid.CreateVersion7();

    /// <inheritdoc />
    public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        requests.Add(request);
        return ValueTask.FromResult(FixedOutcomeResults.Create<TResponse>(status, ResultId));
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TResponse> Send<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct) =>
        throw new NotSupportedException();
}
