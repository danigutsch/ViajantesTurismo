using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Operations;

/// <summary>Counts the controls that pass validation.</summary>
internal sealed class CountingMessagingControlStore : IMessagingControlStore
{
    /// <summary>Gets the number of accepted controls.</summary>
    public int Calls
    {
        get; private set;
    }

    /// <inheritdoc />
    public ValueTask<Result<MessagingControlResult>> Apply(ApplyMessagingControlCommand command, string reason, CancellationToken ct)
    {
        Calls++;
        return ValueTask.FromResult(Result.Ok(MessagingControlResult.Completed));
    }
}
