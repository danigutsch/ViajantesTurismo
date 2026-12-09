using SharedKernel.Mediator;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Records every dispatched request and answers each one with the response the script returns for it.</summary>
/// <param name="answer">Returns the response of a request; it must be of the response type the request declares.</param>
internal sealed class ScriptedSender(Func<object, object> answer) : ISender
{
    private readonly List<object> requests = [];

    /// <summary>Gets the requests received so far, in order.</summary>
    public IReadOnlyList<object> Requests => requests;

    /// <inheritdoc />
    public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        requests.Add(request);
        return ValueTask.FromResult((TResponse)answer(request));
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TResponse> Send<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct) =>
        throw new NotSupportedException();
}
