using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>A documents API call that stays unanswered until the test replies, and records which document it was made for.</summary>
/// <typeparam name="T">The value the call returns.</typeparam>
internal sealed class PendingDocumentsReply<T> where T : class
{
    private readonly TaskCompletionSource<Guid> _requested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<HttpOutcome<T>> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Takes the call: notes the document it was made for and returns the reply that arrives later. Assign it as the fake client's handler.</summary>
    public Task<HttpOutcome<T>> Receive(Guid documentId)
    {
        _requested.TrySetResult(documentId);
        return _reply.Task;
    }

    /// <summary>Waits until the page has made the call and returns the document id it was made for.</summary>
    public async Task<Guid> WaitUntilRequested(CancellationToken ct) => await _requested.Task.WaitAsync(ct);

    /// <summary>Answers the pending call.</summary>
    public void Reply(HttpOutcome<T> outcome) => _reply.TrySetResult(outcome);
}
