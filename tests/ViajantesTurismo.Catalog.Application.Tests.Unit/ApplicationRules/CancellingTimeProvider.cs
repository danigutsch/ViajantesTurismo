namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>A clock that cancels a token source the first time it is read, to cancel work at a known point.</summary>
internal sealed class CancellingTimeProvider(CancellationTokenSource cancellation) : TimeProvider
{
    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        cancellation.Cancel();
        return base.GetUtcNow();
    }
}
