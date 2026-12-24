using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.Consent;
using SharedKernel.AspNetCore.Conversions;
using SharedKernel.AspNetCore.Localization;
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

    private const string PageDeliveryPurpose = "Delivers the pages the visitor asks for and protects the site against abuse.";

    /// <summary>What the site processes for every visitor, whatever is configured: the technical data of each request.</summary>
    private static readonly ProcessingDeclaration PageDelivery = new(
        "Page delivery",
        PageDeliveryPurpose,
        ConsentCategory.StrictlyNecessary,
        dataFlow: new DataFlowDeclaration(["client address", "browser User-Agent", "page address"]));

    /// <summary>How long a browser keeps the visitor's consent decision before the site asks again.</summary>
    public static readonly TimeSpan ConsentLifetime = TimeSpan.FromDays(182);

    /// <summary>
    /// How long the record of each visit is kept in Umami: 13 months, stated in the cookie policy and the privacy notice. The operator
    /// deletes older records in Umami's database.
    /// </summary>
    public static readonly RetentionPeriod VisitRetention = RetentionPeriod.FromMonths(13);

    /// <summary>
    /// Gets the Brazilian Portuguese words of the site's own declarations, by the text as declared. The consent package has those of the
    /// features it knows.
    /// </summary>
    public static IReadOnlyDictionary<string, string> PortugueseTexts
    {
        get;
    } = new Dictionary<string, string>
    {
        [PageDeliveryPurpose] = "Entrega as páginas que o visitante pede e protege o site contra abusos."
    };

    /// <summary>
    /// Adds consent, the operator profile of the privacy notice, the language cookie, and every analytics or marketing feature whose setting is present:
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
        builder.AddOperatorProfile();
        builder.Services.AddProcessingDeclaration(PageDelivery);
        builder.Services.AddCultureChoiceCookie();
        builder.AddPageViews().AddUmami(ResourceNames.Umami, static options =>
        {
            options.RequireConsent = true;
            options.Retention = VisitRetention;
        });
        builder.Services.AddGoogleTag(options => options.MeasurementId = tags.GoogleMeasurementId);
        builder.Services.AddMetaPixel(options => options.PixelId = tags.MetaPixelId);
        builder.AddConversions().AddGa4().AddMeta();
        return builder;
    }

    /// <summary>
    /// Adds the cookie audit and the page-view recorder. Place it after forwarded headers, so the visitor's address is the real one,
    /// and before everything that can answer.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static IApplicationBuilder UsePublicWebPrivacy(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseConsent();
        return app.UsePageViews();
    }
}
