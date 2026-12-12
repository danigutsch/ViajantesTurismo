using System.Reflection;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Creates API clients whose asynchronous calls wait for a gate.</summary>
internal static class HeldApi
{
    /// <summary>Creates a client whose asynchronous calls wait for <paramref name="gate"/> before reaching <paramref name="inner"/>.</summary>
    public static TClient Create<TClient>(TClient inner, Task gate)
        where TClient : class
    {
        var proxy = DispatchProxy.Create<TClient, HeldApiClient<TClient>>();
        ((HeldApiClient<TClient>)(object)proxy).Hold(inner, gate);
        return proxy;
    }

    /// <summary>Replaces the registered client with one whose asynchronous calls wait for <paramref name="gate"/>.</summary>
    public static void HoldRegistered<TClient>(IServiceCollection services, Task gate)
        where TClient : class
    {
        var inner = (TClient)services.Last(descriptor => descriptor.ServiceType == typeof(TClient)).ImplementationInstance!;
        services.AddSingleton(Create(inner, gate));
    }
}
