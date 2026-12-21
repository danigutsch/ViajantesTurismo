using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>A model holding only what the performance smoke depends on.</summary>
/// <param name="Builder">The model builder.</param>
/// <param name="Api">The stand-in API resource.</param>
/// <param name="Identity">The stand-in identity provider resource.</param>
internal sealed record PerformanceModelScenario(
    IDistributedApplicationBuilder Builder,
    IResourceBuilder<IResourceWithEndpoints> Api,
    IResourceBuilder<IResourceWithEndpoints> Identity)
{
    /// <summary>A model with the stand-in API and identity provider.</summary>
    public static PerformanceModelScenario WithDependencies()
    {
        var builder = DistributedApplication.CreateBuilder([]);
        var (api, identity) = PerformanceTestingResourceTestsHelpers.AddDependencies(builder);
        return new PerformanceModelScenario(builder, api, identity);
    }

    /// <summary>A model with the dependencies and the k6 client secret that an enabled smoke reads.</summary>
    public static PerformanceModelScenario WithClientSecret()
    {
        var model = WithDependencies();
        _ = model.Builder.AddGeneratedSecret(ResourceNames.IdentityProviderK6ClientSecret);
        return model;
    }

    /// <summary>Adds the performance smoke with the given host environment.</summary>
    public void AddSmoke(Func<string, string?> environment) => Builder.AddAdminPerformanceSmoke(Api, Identity, environment);
}
