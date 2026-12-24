using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Blazor.Consent;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Builds the policy sources of tag settings that the site itself does not turn on.</summary>
internal static class TagSources
{
    /// <summary>The sources of the Google tag with advertising signals, the only tag that needs a frame.</summary>
    public static TagContentSecurityPolicy GoogleWithAdvertisingSignals()
    {
        using var services = new ServiceCollection()
            .AddGoogleTag(static options =>
            {
                options.MeasurementId = PrivacyTestConfiguration.GoogleMeasurementId;
                options.AdvertisingSignals = true;
            })
            .BuildServiceProvider();
        return services.GetRequiredService<TagContentSecurityPolicy>();
    }
}
