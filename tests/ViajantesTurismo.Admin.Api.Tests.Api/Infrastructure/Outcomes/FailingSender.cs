using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Answers every dispatched request with the same failure.</summary>
/// <param name="failure">The failure of every answer.</param>
internal sealed class FailingSender(Result failure) : ISender
{
    /// <inheritdoc />
    public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct) =>
        ValueTask.FromResult(FixedOutcomeResults.CreateFailure<TResponse>(failure));

    /// <inheritdoc />
    public IAsyncEnumerable<TResponse> Send<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct) =>
        throw new NotSupportedException();
}
