namespace ViajantesTurismo.Public.Web.Tests.Hosting;

/// <summary>
/// The reviewed privacy catalogs of the public site. A change here changes what visitors are told and asks every visitor for
/// consent again, so review it as a change to the cookie policy.
/// </summary>
internal static class ApprovedPrivacyCatalogs
{
    /// <summary>The catalog when no analytics or marketing feature is configured.</summary>
    public const string WithoutTrackers =
        """
        version: f3724e4e65bcdff4
        requires consent: none

        feature: Antiforgery
          purpose: Protects forms against requests that another site sends in the visitor's name.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: .AspNetCore.Antiforgery.* | StrictlyNecessary | session | first party | Holds the antiforgery token of the visitor's browser session.

        feature: Consent
          purpose: Remembers the visitor's choices about cookies and similar technologies.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: consent | StrictlyNecessary | 182.00:00:00 | first party | Stores the version of the privacy declarations and the categories the visitor accepted.

        """;

    /// <summary>The catalog when Umami, the Google tag, the Meta Pixel and both conversion targets are configured.</summary>
    public const string WithEveryTracker =
        """
        version: 40d477576cc77a7d
        requires consent: Analytics, Marketing

        feature: Antiforgery
          purpose: Protects forms against requests that another site sends in the visitor's name.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: .AspNetCore.Antiforgery.* | StrictlyNecessary | session | first party | Holds the antiforgery token of the visitor's browser session.

        feature: Consent
          purpose: Remembers the visitor's choices about cookies and similar technologies.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: consent | StrictlyNecessary | 182.00:00:00 | first party | Stores the version of the privacy declarations and the categories the visitor accepted.

        feature: Conversions: Google Analytics
          purpose: Reports conversions such as purchases from the server to Google Analytics, joined to the visitor's browser through the _ga cookie that the Google tag sets.
          category: Analytics
          requires consent: yes
          retention: session
          storage keys: none
          data: Google Analytics client identifier from the _ga cookie, advertising consent signals (ad_user_data, ad_personalization), conversion event name and identifier, conversion value and currency
          processor: Google Analytics (Google LLC) | Outside the EU and Brazil: the United States and other countries where Google operates | third party | https://policies.google.com/privacy

        feature: Conversions: Meta
          purpose: Reports conversions such as purchases from the server to Meta for advertising measurement, matched to the visitor's browser through the Meta Pixel cookies.
          category: Marketing
          requires consent: yes
          retention: session
          storage keys: none
          data: Meta Pixel browser identifiers from the _fbp and _fbc cookies, browser User-Agent, client address, conversion event name and identifier, conversion value and currency, hashed e-mail address and phone number, when the visitor gave them, page address without query or fragment
          processor: Meta Platforms | Outside the EU and Brazil: the United States and other countries where Meta operates | third party | https://www.facebook.com/privacy/policy/

        feature: GoogleTag
          purpose: Measures how the site is used with Google Analytics.
          category: Analytics
          requires consent: yes
          retention: session
          storage keys: none
          data: approximate location, browser and device data, page address, pseudonymous visitor identifier
          processor: Google LLC | United States (outside the EU and Brazil) | third party | https://policies.google.com/privacy
          cookie: _ga | Analytics | 400.00:00:00 | first party | Tells visitors apart to measure how the site is used.
          cookie: _ga_* | Analytics | 400.00:00:00 | first party | Keeps the session state of Google Analytics.

        feature: MetaPixel
          purpose: Measures and personalises advertising with the Meta Pixel.
          category: Marketing
          requires consent: yes
          retention: session
          storage keys: none
          data: browser and device data, page address, page views and events, pseudonymous visitor identifier
          processor: Meta Platforms, Inc. | United States (outside the EU and Brazil) | third party | https://www.facebook.com/privacy/policy/
          cookie: _fbc | Marketing | 90.00:00:00 | first party | Remembers the advertisement that led to the visit.
          cookie: _fbp | Marketing | 90.00:00:00 | first party | Tells browsers apart to measure advertising on Meta.

        feature: Web analytics
          purpose: Counts page views on the operator's own Umami server, from the server, without a script or a cookie.
          category: Analytics
          requires consent: no
          retention: session
          storage keys: none
          data: browser User-Agent, client address shortened to its network, first language tag of Accept-Language, host name, page path and utm_* query values, referring page on another site, without query or fragment
          processor: Umami (self-hosted) | The operator's own server | self-hosted | no notice link

        """;
}
