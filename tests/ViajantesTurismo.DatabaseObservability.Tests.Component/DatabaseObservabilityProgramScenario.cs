using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ViajantesTurismo.DatabaseObservability.Tests.Component;

/// <summary>Runs the service's entry point and asks the host it builds to stop as soon as it has started.</summary>
internal sealed class DatabaseObservabilityProgramScenario :
    IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
{
    private static readonly TimeSpan RunLimit = TimeSpan.FromSeconds(60);
    private readonly Lock gate = new();
    private readonly List<IDisposable> subscriptions = [];
    private int startedHosts;

    /// <summary>Gets the number of hosts that the entry point built and started.</summary>
    public int StartedHosts => Volatile.Read(ref startedHosts);

    /// <summary>Runs the entry point with the command-line arguments until it returns or throws.</summary>
    public async Task Run(string[] args, CancellationToken ct)
    {
        var entryPoint = typeof(DatabaseObservabilityHostConfiguration).Assembly.EntryPoint
            ?? throw new InvalidOperationException("The service assembly has no entry point.");
        Track(DiagnosticListener.AllListeners.Subscribe(this));
        try
        {
            await Task.Run(() => entryPoint.Invoke(null, [args]), ct).WaitAsync(RunLimit, ct);
        }
        catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Throw(exception.InnerException);
        }
    }

    /// <inheritdoc />
    public void OnNext(DiagnosticListener value)
    {
        if (value.Name == "Microsoft.Extensions.Hosting")
        {
            Track(value.Subscribe(this));
        }
    }

    /// <inheritdoc />
    public void OnNext(KeyValuePair<string, object?> value)
    {
        if (value is not { Key: "HostBuilt", Value: IHost host })
        {
            return;
        }

        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        _ = lifetime.ApplicationStarted.Register(() =>
        {
            _ = Interlocked.Increment(ref startedHosts);
            lifetime.StopApplication();
        });
    }

    /// <inheritdoc />
    public void OnCompleted()
    {
    }

    /// <inheritdoc />
    public void OnError(Exception error)
    {
    }

    /// <summary>Stops observing host construction.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }

            subscriptions.Clear();
        }
    }

    private void Track(IDisposable subscription)
    {
        lock (gate)
        {
            subscriptions.Add(subscription);
        }
    }
}
