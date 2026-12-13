using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Records validated messaging controls and returns the selected store result.</summary>
/// <param name="result">The outcome returned for every accepted control.</param>
public sealed class RecordingMessagingControlStore(Result<MessagingControlResult> result) : IMessagingControlStore
{
    /// <summary>Gets the number of controls that reached the store.</summary>
    public int Calls
    {
        get;
        private set;
    }

    /// <summary>Gets the command accepted for execution.</summary>
    public ApplyMessagingControlCommand? Received
    {
        get;
        private set;
    }

    /// <summary>Gets the normalized reason passed to the audit.</summary>
    public string? Reason
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public ValueTask<Result<MessagingControlResult>> Apply(ApplyMessagingControlCommand command, string reason, CancellationToken ct)
    {
        Calls++;
        Received = command;
        Reason = reason;
        return ValueTask.FromResult(result);
    }
}
