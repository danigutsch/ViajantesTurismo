using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.AI;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Builds the HTTP client the Catalog AI text generator is given.</summary>
internal static class CatalogAiHttpClientTestServices
{
    /// <summary>Returns the base address of the generator's HTTP client for a development host with the given provider endpoint.</summary>
    public static Uri? ResolveGeneratorBaseAddress(string? endpoint)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{LiteLlmImageTextGeneratorOptions.SectionName}:{nameof(LiteLlmImageTextGeneratorOptions.Endpoint)}"] = endpoint
        });
        builder.AddCatalogAiTextGeneration();
        using var provider = builder.Services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("IImageTextGenerator");
        return client.BaseAddress;
    }
}
