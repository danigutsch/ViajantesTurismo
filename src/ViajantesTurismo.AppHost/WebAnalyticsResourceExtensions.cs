using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost;

/// <summary>Adds the opt-in self-hosted Umami web analytics of the public site to the Aspire model.</summary>
internal static class WebAnalyticsResourceExtensions
{
    /// <summary>The configuration key that turns the local Umami on.</summary>
    internal const string FeatureConfigurationKey = "Aspire:Features:WebAnalytics";

    private const string LocalDomain = "localhost";

    /// <summary>
    /// Adds Umami with a PostgreSQL server of its own and the public site's website in it, when
    /// <see cref="FeatureConfigurationKey"/> is <c>true</c> in a composition that allows developer tooling.
    /// </summary>
    /// <remarks>
    /// The resources have the session lifetime and no volume, so each run starts from an empty Umami. A deployment gives Public Web
    /// the connection string of its own Umami instead.
    /// </remarks>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="includeDeveloperTooling">Whether the AppHost composition allows local developer tools.</param>
    /// <returns>The website whose connection string Public Web references, or <see langword="null"/> when the feature is off.</returns>
    public static IResourceBuilder<UmamiWebsiteResource>? AddWebAnalytics(this IDistributedApplicationBuilder builder, bool includeDeveloperTooling)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var enabled = string.Equals(builder.Configuration[FeatureConfigurationKey], bool.TrueString, StringComparison.OrdinalIgnoreCase);
        return includeDeveloperTooling && enabled
            ? builder.AddUmami(ResourceNames.Umami).AddWebsite(ResourceNames.UmamiPublicWebsite, LocalDomain)
            : null;
    }
}
