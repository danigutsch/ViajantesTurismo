using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SharedKernel.AI;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Registers the Catalog AI text generation services for configuration tests.</summary>
internal static class CatalogAiTextGenerationTestServices
{
    /// <summary>Registers AI text generation in an environment with a configured provider endpoint and returns the bound options.</summary>
    public static LiteLlmImageTextGeneratorOptions Register(string environmentName, string? endpoint)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environmentName });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{LiteLlmImageTextGeneratorOptions.SectionName}:{nameof(LiteLlmImageTextGeneratorOptions.Endpoint)}"] = endpoint
        });

        builder.AddCatalogAiTextGeneration();
        return (LiteLlmImageTextGeneratorOptions)builder.Services
            .Single(descriptor => descriptor.ServiceType == typeof(LiteLlmImageTextGeneratorOptions))
            .ImplementationInstance!;
    }
}
