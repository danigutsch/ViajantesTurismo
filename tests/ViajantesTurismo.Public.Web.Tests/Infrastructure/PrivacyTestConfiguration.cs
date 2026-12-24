namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Privacy settings of the public site for tests; every value is a placeholder.</summary>
internal static class PrivacyTestConfiguration
{
    /// <summary>The legal name shown as the controller.</summary>
    public const string LegalName = "Controller legal name for tests";

    /// <summary>The e-mail address for privacy requests.</summary>
    public const string Email = "privacy@controller.example.test";

    /// <summary>The Google measurement id.</summary>
    public const string GoogleMeasurementId = "G-TEST123456";

    /// <summary>The Meta Pixel id.</summary>
    public const string MetaPixelId = "1234567890";

    /// <summary>Complete details of the controller.</summary>
    public static IReadOnlyDictionary<string, string?> Controller
    {
        get;
    } = new Dictionary<string, string?>
    {
        ["PublicWeb:Privacy:Controller:LegalName"] = LegalName,
        ["PublicWeb:Privacy:Controller:TaxNumber"] = "000000000",
        ["PublicWeb:Privacy:Controller:PostalAddress"] = "Postal address for tests",
        ["PublicWeb:Privacy:Controller:Email"] = Email
    };

    /// <summary>Umami, the Google tag, the Meta Pixel and both conversion targets, with the controller details.</summary>
    public static IReadOnlyDictionary<string, string?> EveryTracker
    {
        get;
    } = new Dictionary<string, string?>(Controller)
    {
        ["ConnectionStrings:umami"] = "Endpoint=http://umami.test;WebsiteId=7d0a4f0e-6f0b-4a57-9d3c-2d6a3f0f8a11",
        ["ConnectionStrings:ga4"] = "MeasurementId=" + GoogleMeasurementId + ";ApiSecret=testApiSecret123",
        ["ConnectionStrings:meta"] = "DatasetId=" + MetaPixelId + ";AccessToken=testAccessToken123",
        ["PublicWeb:Privacy:GoogleTag:MeasurementId"] = GoogleMeasurementId,
        ["PublicWeb:Privacy:MetaPixel:PixelId"] = MetaPixelId
    };
}
