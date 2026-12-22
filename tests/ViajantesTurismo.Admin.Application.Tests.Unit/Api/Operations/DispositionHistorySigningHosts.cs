using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Api.Operations;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

/// <summary>Builds the signing options validator for a host running in a named environment.</summary>
internal static class DispositionHistorySigningHosts
{
    /// <summary>Creates the validator of a host whose environment has the given name.</summary>
    public static DispositionHistorySigningOptionsValidator In(string environmentName) =>
        new(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = environmentName,
        });
}
