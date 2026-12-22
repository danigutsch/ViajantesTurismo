using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Assertions on why a host refused to start.</summary>
internal static class StartupAssertions
{
    /// <summary>Asserts the host refused its configuration, with a message naming each of <paramref name="named" />.</summary>
    public static void ShouldRejectTheConfiguration(this Exception failure, params string[] named)
    {
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        foreach (var name in named)
        {
            failure.Message.ShouldContain(name, StringComparison.Ordinal);
        }
    }
}
