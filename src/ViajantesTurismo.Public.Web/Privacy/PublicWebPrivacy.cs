using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.Consent;
using SharedKernel.AspNetCore.Conversions;
using SharedKernel.AspNetCore.WebAnalytics;
using SharedKernel.Blazor.Consent;
using SharedKernel.Privacy;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Public.Web.Privacy;

/// <summary>
/// Composes consent, page-view analytics, the third-party tags and the conversion targets of Public Web. Each feature is on only
/// when its own setting is present, and declares itself in the privacy catalog only then.
/// </summary>
internal static class PublicWebPrivacy
{
    /// <summary>The configuration key of the Google tag measurement id; without it no Google tag is rendered or declared.</summary>
    public const string GoogleMeasurementIdKey = "PublicWeb:Privacy:GoogleTag:MeasurementId";

    /// <summary>The configuration key of the Meta Pixel id; without it no pixel is rendered or declared.</summary>
    public const string MetaPixelIdKey = "PublicWeb:Privacy:MetaPixel:PixelId";

    /// <summary>How long a browser keeps the visitor's consent decision before the site asks again.</summary>
    public static readonly TimeSpan ConsentLifetime = TimeSpan.FromDays(182);

    /// <summary>
    /// Adds consent, the controller details of the privacy notice, and every analytics or marketing feature whose setting is present:
    /// Umami page views (<c>ConnectionStrings:umami</c>), the Google tag (<see cref="GoogleMeasurementIdKey"/>), the Meta Pixel
    /// (<see cref="MetaPixelIdKey"/>), and the Google Analytics 4 and Meta conversion targets (<c>ConnectionStrings:ga4</c>,
    /// <c>ConnectionStrings:meta</c>).
    /// </summary>
    /// <param name="builder">The application builder.</param>
    /// <returns>The same builder.</returns>
    public static WebApplicationBuilder AddPublicWebPrivacy(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tags = new PublicWebTags(builder.Configuration[GoogleMeasurementIdKey], builder.Configuration[MetaPixelIdKey]);
        builder.Services.AddSingleton(tags);
        builder.Services.AddCspNonce();
        builder.AddConsent(static options => options.Lifetime = ConsentLifetime);
        builder.AddPageViews().AddUmami(ResourceNames.Umami);
        builder.Services.AddGoogleTag(options => options.MeasurementId = tags.GoogleMeasurementId);
        builder.Services.AddMetaPixel(options => options.PixelId = tags.MetaPixelId);
        builder.AddConversions().AddGa4().AddMeta();
        builder.Services.AddPrivacyController(builder.Configuration, builder.Environment);
        return builder;
    }

    /// <summary>
    /// Adds the cookie audit and the page-view recorder. Place it after forwarded headers, so the visitor's address is the real one,
    /// and before everything that can answer.
    /// </summary>
    /// <remarks>
    /// A page view is recorded only for a visitor who granted Analytics while some declaration asks for that consent, so nothing
    /// reaches Umami from a visitor who was not asked or who refused.
    /// </remarks>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static IApplicationBuilder UsePublicWebPrivacy(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseConsent();
        // WORKAROUND: the pinned web analytics package sends every page view to Umami whatever the visitor decided. This branch
        // can go when the Umami target itself requires consent.
        return app.UseWhen(HasAnalyticsConsent, static consented => consented.UsePageViews());
    }

    private static bool HasAnalyticsConsent(HttpContext context)
    {
        var services = context.RequestServices;
        return services.GetRequiredService<PrivacyCatalog>().CategoriesRequiringConsent.Contains(ConsentCategory.Analytics)
            && services.GetRequiredService<IConsentAccessor>().GetState(context).IsGranted(ConsentCategory.Analytics);
    }
}
