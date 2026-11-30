using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.AI;
using ViajantesTurismo.Catalog.Application.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Registers the AI text generation services Catalog uses for image accessibility text.</summary>
internal static class CatalogAiTextGenerationDependencyInjection
{
    /// <summary>Registers the LiteLLM image text generator, its options, and generation provenance.</summary>
    internal static TApplicationBuilder AddCatalogAiTextGeneration<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        var options = CreateOptions(builder.Configuration, builder.Environment);

        builder.Services.AddSingleton(options);
        var adapterAssembly = typeof(LiteLlmImageTextGenerator).Assembly;
        var promptImplementationVersion = adapterAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? adapterAssembly.GetName().Version?.ToString()
            ?? "unreported";
        var nonSecretConfiguration = string.Join("\n", options.Model, options.ChatCompletionsPath, options.Endpoint?.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped));
        var configurationFingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(nonSecretConfiguration)));
        builder.Services.AddSingleton(new MediaImageAccessibilityGenerationProvenance("litellm", options.Model ?? "unconfigured", promptImplementationVersion, configurationFingerprint));
        builder.Services.AddHttpClient<IImageTextGenerator, LiteLlmImageTextGenerator>((serviceProvider, client) =>
        {
            var configuredOptions = serviceProvider.GetRequiredService<LiteLlmImageTextGeneratorOptions>();
            if (configuredOptions.Endpoint is not null)
            {
                client.BaseAddress = configuredOptions.Endpoint;
            }
        });

        return builder;
    }

    private static LiteLlmImageTextGeneratorOptions CreateOptions(IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection(LiteLlmImageTextGeneratorOptions.SectionName);
        var endpointValue = section[nameof(LiteLlmImageTextGeneratorOptions.Endpoint)];
        var endpoint = string.IsNullOrWhiteSpace(endpointValue) ? null : RequireProviderEndpoint(endpointValue, environment);

        return new LiteLlmImageTextGeneratorOptions
        {
            Endpoint = endpoint,
            ApiKey = section[nameof(LiteLlmImageTextGeneratorOptions.ApiKey)],
            Model = section[nameof(LiteLlmImageTextGeneratorOptions.Model)],
            ChatCompletionsPath = section[nameof(LiteLlmImageTextGeneratorOptions.ChatCompletionsPath)] ?? "/v1/chat/completions"
        };
    }

    /// <summary>
    /// Parses the configured provider endpoint. The provider key travels to it, so it must be an absolute HTTPS URI; plain HTTP
    /// is accepted only in Development. The exception names the configuration key and never the configured value.
    /// </summary>
    private static Uri RequireProviderEndpoint(string endpointValue, IHostEnvironment environment)
    {
        const string key = $"{LiteLlmImageTextGeneratorOptions.SectionName}:{nameof(LiteLlmImageTextGeneratorOptions.Endpoint)}";
        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out var endpoint))
        {
            throw new InvalidOperationException($"Configuration value '{key}' must be an absolute URI.");
        }

        var isHttps = string.Equals(endpoint.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal);
        var isDevelopmentHttp = environment.IsDevelopment() && string.Equals(endpoint.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal);
        return isHttps || isDevelopmentHttp
            ? endpoint
            : throw new InvalidOperationException($"Configuration value '{key}' must use HTTPS; HTTP is accepted only in Development.");
    }
}
