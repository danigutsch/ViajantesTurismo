namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Privacy settings of the public site for tests; every value is invented.</summary>
internal static class PrivacyTestConfiguration
{
    /// <summary>The legal name shown as the controller.</summary>
    public const string LegalName = "Example Tours Ltd";

    /// <summary>The e-mail address for privacy requests.</summary>
    public const string Email = "privacy@tours.example";

    /// <summary>The address that takes complaints.</summary>
    public const string ComplaintAddress = "https://authority.example/complaints";

    /// <summary>The Google measurement id.</summary>
    public const string GoogleMeasurementId = "G-TEST123456";

    /// <summary>The Meta Pixel id.</summary>
    public const string MetaPixelId = "1234567890";

    /// <summary>A complete operator profile for a site without a third-party tracker.</summary>
    public static IReadOnlyDictionary<string, string?> OperatorProfile
    {
        get;
    } = new Dictionary<string, string?>
    {
        ["OperatorProfile:LegalName"] = LegalName,
        ["OperatorProfile:PostalAddress"] = "1 Example Street\n12345 Exampletown",
        ["OperatorProfile:Email"] = Email,
        ["OperatorProfile:Identification:0:Label"] = "Company number",
        ["OperatorProfile:Identification:0:Value"] = "12345678",
        ["OperatorProfile:Regions:0"] = "Northland",
        ["OperatorProfile:Regimes:0"] = "Gdpr",
        ["OperatorProfile:SupervisoryAuthorities:0:Name"] = "Example Authority",
        ["OperatorProfile:SupervisoryAuthorities:0:ComplaintAddress"] = ComplaintAddress,
        ["OperatorProfile:LegalBases:0:Feature"] = "Antiforgery",
        ["OperatorProfile:LegalBases:0:Basis"] = "LegalObligation",
        ["OperatorProfile:LegalBases:1:Feature"] = "Consent",
        ["OperatorProfile:LegalBases:1:Basis"] = "LegalObligation",
        ["OperatorProfile:LegalBases:2:Feature"] = "Localization",
        ["OperatorProfile:LegalBases:2:Basis"] = "Contract",
        ["OperatorProfile:LegalBases:3:Feature"] = "Page delivery",
        ["OperatorProfile:LegalBases:3:Basis"] = "LegitimateInterests",
        ["OperatorProfile:LegalBases:3:Interest"] = "Running a working site"
    };

    /// <summary>The texts of <see cref="OperatorProfile"/> that differ on the Portuguese pages.</summary>
    public static IReadOnlyDictionary<string, string?> PortugueseOperatorProfile
    {
        get;
    } = new Dictionary<string, string?>
    {
        ["OperatorProfile:Localized:pt-BR:Identification:0:Label"] = "Número da empresa"
    };

    /// <summary>Umami alone.</summary>
    public static IReadOnlyDictionary<string, string?> UmamiOnly
    {
        get;
    } = new Dictionary<string, string?>
    {
        ["ConnectionStrings:umami"] = "Endpoint=http://umami.test;WebsiteId=7d0a4f0e-6f0b-4a57-9d3c-2d6a3f0f8a11"
    };

    /// <summary>Both server-side conversion targets without a browser tag.</summary>
    public static IReadOnlyDictionary<string, string?> ConversionsOnly
    {
        get;
    } = new Dictionary<string, string?>
    {
        ["ConnectionStrings:ga4"] = "MeasurementId=" + GoogleMeasurementId + ";ApiSecret=testApiSecret123",
        ["ConnectionStrings:meta"] = "DatasetId=" + MetaPixelId + ";AccessToken=testAccessToken123"
    };

    /// <summary>Umami, the Google tag, the Meta Pixel and both conversion targets, with the operator profile.</summary>
    public static IReadOnlyDictionary<string, string?> EveryTracker
    {
        get;
    } = new Dictionary<string, string?>([.. OperatorProfile, .. UmamiOnly, .. ConversionsOnly])
    {
        ["PublicWeb:Privacy:GoogleTag:MeasurementId"] = GoogleMeasurementId,
        ["PublicWeb:Privacy:MetaPixel:PixelId"] = MetaPixelId
    };

    /// <summary><see cref="EveryTracker"/> with a safeguard for each recipient outside the operator's regions.</summary>
    public static IReadOnlyDictionary<string, string?> EveryTrackerWithSafeguards
    {
        get;
    } = new Dictionary<string, string?>(EveryTracker)
    {
        ["OperatorProfile:Transfers:0:Processor"] = "Google LLC",
        ["OperatorProfile:Transfers:0:Safeguard"] = "Consent",
        ["OperatorProfile:Transfers:1:Processor"] = "Google Analytics (Google LLC)",
        ["OperatorProfile:Transfers:1:Safeguard"] = "Consent",
        ["OperatorProfile:Transfers:2:Processor"] = "Meta Platforms, Inc.",
        ["OperatorProfile:Transfers:2:Safeguard"] = "Consent",
        ["OperatorProfile:Transfers:3:Processor"] = "Meta Platforms",
        ["OperatorProfile:Transfers:3:Safeguard"] = "Consent"
    };
}
