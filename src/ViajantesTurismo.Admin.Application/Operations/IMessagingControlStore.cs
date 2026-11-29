using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Operations;

/// <summary>Applies a validated messaging control and its private audit record in the current transaction.</summary>
public interface IMessagingControlStore
{
    /// <summary>Applies the control once and recognizes an exact replay of the same request.</summary>
    /// <param name="command">The validated control.</param>
    /// <param name="reason">The trimmed operator reason to retain in the audit.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The control's value, or a typed not-found or conflict error.</returns>
    ValueTask<Result<MessagingControlResult>> Apply(ApplyMessagingControlCommand command, string reason, CancellationToken ct);
}
