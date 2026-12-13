using Microsoft.AspNetCore.Components.Server.Circuits;
using SharedKernel.IntegrationTesting;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>Counts the browser activities a circuit has finished handling, so a test can wait until the server saw an event.</summary>
internal sealed class CircuitActivityProbe : CircuitHandler
{
    private int _handled;

    /// <summary>Gets the number of inbound activities handled so far.</summary>
    public int Handled => Volatile.Read(ref _handled);

    /// <inheritdoc />
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            try
            {
                await next(context);
            }
            finally
            {
                Interlocked.Increment(ref _handled);
            }
        };

    /// <summary>Waits until the circuit has handled an activity that was still pending at the given count.</summary>
    /// <param name="handledBefore">The count read before the browser event was sent.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task WaitForActivityAfter(int handledBefore, CancellationToken ct) =>
        _ = await Eventually.Until(
            _ => Task.FromResult(Handled > handledBefore ? "handled" : null), TimeSpan.FromSeconds(30), ct);
}
