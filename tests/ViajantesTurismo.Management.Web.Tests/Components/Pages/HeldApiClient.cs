using System.Reflection;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Wraps an API client so that every asynchronous call waits for a gate before it reaches the wrapped client.</summary>
/// <typeparam name="TClient">The API client interface.</typeparam>
public class HeldApiClient<TClient> : DispatchProxy
    where TClient : class
{
    private static readonly MethodInfo HoldValueMethod =
        typeof(HeldApiClient<TClient>).GetMethod(nameof(HoldValue), BindingFlags.NonPublic | BindingFlags.Static)!;

    private TClient? _inner;
    private Task _gate = Task.CompletedTask;

    /// <summary>Sets the wrapped client and the gate its asynchronous calls wait for.</summary>
    internal void Hold(TClient inner, Task gate)
    {
        _inner = inner;
        _gate = gate;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        var returnType = targetMethod.ReturnType;
        if (returnType == typeof(Task))
        {
            return HoldTask(_gate, () => (Task)targetMethod.Invoke(_inner, args)!);
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            Func<object> call = () => targetMethod.Invoke(_inner, args)!;
            return HoldValueMethod.MakeGenericMethod(returnType.GetGenericArguments()[0]).Invoke(null, [_gate, call]);
        }

        return targetMethod.Invoke(_inner, args);
    }

    private static async Task HoldTask(Task gate, Func<Task> call)
    {
        await gate;
        await call();
    }

    private static async Task<TValue> HoldValue<TValue>(Task gate, Func<object> call)
    {
        await gate;
        return await (Task<TValue>)call();
    }
}
