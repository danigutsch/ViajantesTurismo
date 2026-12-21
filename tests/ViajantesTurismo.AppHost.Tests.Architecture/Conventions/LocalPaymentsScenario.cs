using ViajantesTurismo.Resources;
using Aspire.Hosting;
using static ViajantesTurismo.AppHost.Tests.Architecture.Conventions.AppHostPaymentsTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>A developer machine whose AppHost keeps its generated payment material in its own temporary directory.</summary>
internal sealed class LocalPaymentsScenario : IDisposable
{
    /// <summary>The directory for generated payment material. It does not exist until a run writes to it.</summary>
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), $"vt-local-payments-{Guid.NewGuid():N}");

    /// <summary>Creates a run-mode builder over the directory.</summary>
    public IDistributedApplicationBuilder Builder() => CreateBuilder(Directory);

    /// <summary>Creates a publish-mode builder over the directory.</summary>
    public IDistributedApplicationBuilder PublishBuilder() => CreatePublishBuilder(Directory);

    /// <summary>Models the product resources on the builder and returns what the Admin API receives.</summary>
    public static async Task<PaymentsEnvironment> Run(IDistributedApplicationBuilder builder, HostedProfile profile = HostedProfile.Full)
    {
        AppHostComposition.AddProductResources(builder, profile);
        return new PaymentsEnvironment(await ApiEnvironment(builder));
    }

    /// <summary>Starting state: the AppHost has already run once over the directory.</summary>
    public async Task<PaymentsEnvironment> FirstRun() => await Run(Builder());

    /// <summary>Removes the generated material.</summary>
    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }
}
