namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>The cookies and data flows the management site is approved to declare, as <c>PrivacyCatalogSnapshot</c> renders them.</summary>
internal static class ApprovedPrivacyCatalog
{
    /// <summary>The approved declarations.</summary>
    public const string Text =
        """
        version: 81486234823fb96b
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

        feature: Backend-for-frontend session
          purpose: Keeps the visitor signed in and completes the sign-in with the identity provider.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: .AspNetCore.Cookies* | StrictlyNecessary | session | first party | Holds the sign-in session, or the identifier of the server-side ticket, in chunks when it is large.
          cookie: .AspNetCore.Correlation.* | StrictlyNecessary | 00:15:00 | first party | Ties a sign-in answer to the browser that started it.
          cookie: .AspNetCore.OpenIdConnect.Nonce.* | StrictlyNecessary | 00:15:00 | first party | Protects the sign-in against a replayed identity token.

        feature: Consent
          purpose: Remembers the visitor's choices about cookies and similar technologies.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: consent | StrictlyNecessary | 182.00:00:00 | first party | Stores the version of the privacy declarations and the categories the visitor accepted.

        feature: Management session
          purpose: Keeps a member of staff signed in to the management site.
          category: StrictlyNecessary
          requires consent: no
          retention: session
          storage keys: none
          data: none
          processor: none
          cookie: __Host-viajantes-management* | StrictlyNecessary | 08:00:00 | first party | Holds the identifier of the sign-in session that the server keeps, in chunks when it is large.

        """;
}
