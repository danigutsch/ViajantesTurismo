using System.Runtime.CompilerServices;

namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>Sets how long a component test waits for a condition.</summary>
internal static class ComponentWaits
{
    /// <summary>
    /// Gives every wait enough time for the first render of a state. The runtime compiles that code during the wait, which takes
    /// longer than the one second of bUnit when other processes keep the processor busy. A wait ends as soon as its condition holds.
    /// </summary>
    [ModuleInitializer]
    internal static void UseTimeoutForBusyMachines() => BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(30);
}
