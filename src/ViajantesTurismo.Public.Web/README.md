# ViajantesTurismo.Public.Web

Public-facing website for customer discovery and interactions.

This project follows ADR-020 by keeping public audience concerns separate from internal management workflows. It should
not reference `ViajantesTurismo.Management.Web` or operator-only UI dependencies.

## Current scope

- Every page lives under a culture segment: `/en/...` (default) or `/pt/...`.
    - Landing page at `/{culture}/` with Catalog-backed hero content.
    - Published tour listing at `/{culture}/group-bike-tours`.
    - Published tour detail at `/{culture}/group-bike-tours/{Slug}` with gallery rendering.
    - Photo gallery at `/{culture}/gallery`.
- The URL culture maps to the Catalog content language at the boundary: `pt` requests `pt-BR` content and `en` requests
  `en-US` (`PublicSiteCultures`). The page `lang`, `hreflang` and `og:locale` use the content language.
- Configurable public website theme: Branding colours and fonts are served at `/theme.css` as overrides of the design tokens
  of `PandaBear.SharedKernel.Blazor.Site`, with safe defaults. The content security policy keeps `style-src 'self'`, so the
  host page renders no inline `<style>`.
- `/robots.txt` and `/sitemap.xml`; the sitemap lists every page once per culture with `hreflang` alternates and
  `x-default`.
- Cookie policy at `/{culture}/cookies` and privacy notice at `/{culture}/privacy`, linked from the footer of every page.
- Standard service defaults and health endpoints through `MapHealthEndpoints()`.
- Aspire AppHost registration as `ResourceNames.PublicWebApp`.

## Feature ownership

| Area | Source | Tests in `ViajantesTurismo.Public.Web.Tests` |
| --- | --- | --- |
| Home | `Components/Pages/Home` owns the localized landing page, published content fallback, and featured tours | `Components/Pages/Home` |
| Gallery | `Components/Pages/Gallery` owns published photo groups, captions, and empty or unavailable states | `Components/Pages/Gallery` |
| Tours | `Components/Pages/Tours` owns published tour listing and detail pages, including links and detail metadata | `Components/Pages/Tours` |
| Shared presentation | `Components/Shared` owns the tour card, rendition mapping, and common page-head rendering | `Components/Shared` and `SearchMetadata` |
| Catalog | `Catalog` owns the anonymous outbound client and its request pipeline. Catalog contracts own the DTOs and client implementation | `Catalog` |
| Branding | `Branding` owns the public client and theme mapping used by the layout and stylesheet | `Branding` |
| Privacy | `Privacy` owns the consent, page-view, tag, conversion and operator profile registration; `Components/Pages/Privacy` owns the cookie policy and the privacy notice; `MapCultureChoice` and `LanguageSwitcher` own the language switch | `Hosting/PublicWebConsentTests`, `PublicWebPrivacyPagesTests`, `PublicWebPrivacyCatalogTests` and `PublicWebLanguageChoiceTests` |
| Hosting | `Program.cs`, host endpoints, culture and canonical links, cache, security, and the layout span features | `Hosting` and `SearchMetadata` |

The host composes the Catalog and Branding clients through their registration extensions. It also owns anonymous
routing, the local Catalog media proxy, canonical origin, and middleware order. Publication, validation, and locale
content remain in their owning Catalog and shared contracts. Test host and sample tour builders live in the test
project's `Infrastructure` folder.

## Privacy and consent

The decisions are recorded in [ADR-050](../../docs/adr/20261223-public-site-privacy-and-consent.md). Nothing that needs
consent is on by default: each feature turns on by configuration alone.

| Configuration | Turns on | Consent category |
| --- | --- | --- |
| `ConnectionStrings:umami` (`Endpoint=<Umami address>;WebsiteId=<id>`) | Server-side page views to a self-hosted Umami | Analytics |
| `PublicWeb:Privacy:GoogleTag:MeasurementId` | Google tag in Basic consent mode | Analytics |
| `PublicWeb:Privacy:MetaPixel:PixelId` | Meta Pixel | Marketing |
| `ConnectionStrings:ga4` (`MeasurementId=<id>;ApiSecret=<secret>`) | Server-side conversions to Google Analytics | Analytics |
| `ConnectionStrings:meta` (`DatasetId=<id>;AccessToken=<token>`) | Server-side conversions to Meta | Marketing |

- Every cookie and data flow is declared in the privacy catalog. `UseConsent` fails a Development or test request that
  sets an undeclared cookie, and `ApprovedPrivacyCatalogs` in the tests holds the approved declarations: a change to
  what the site declares fails `PublicWebPrivacyCatalogTests` until the approved text is updated on purpose.
- Declarations are written in English. On the Portuguese pages the consent package translates the texts of its own features,
  and `PublicWebPrivacy.PortugueseTexts` those that the site declares itself. A test fails while one is missing.
- The banner renders only when a configured feature needs consent. The decision is kept in the `consent` cookie for
  182 days, and a changed catalog asks again. The cookie policy page carries the form that changes or withdraws it.
- A page view reaches Umami only after the visitor consented to Analytics. The site declares that the record of a visit is
  kept for 13 months; Umami deletes nothing by itself, so the operator deletes older records in its database.
- Without a tag the content security policy admits only the site. With one, it also admits the sources that the configured
  tags need, and `script-src` carries a nonce per response.
- The language switcher is a form that posts to `/language/{culture}`. It remembers the choice in the session cookie
  `culture-choice` and leads to the same page in that language; no other request sets the cookie. The endpoint refuses a
  post from another site by the browser's `Sec-Fetch-Site` or `Origin` header. It uses no antiforgery token, because the
  token's cookie would keep every page out of shared caches.
- The `OperatorProfile` section holds every fact about the operator and every condition that depends on its law or size: the
  controller, identification lines, officer, representative, authorities, rights, legal bases, transfers and retention. The
  repository holds no value. Outside Development the site refuses to start while a required setting is missing; in
  Development the notice marks it as not configured. [Configuration standards](../../docs/CONFIGURATION.md) lists the keys.
- The operator has the notice reviewed by a lawyer before the site goes live.
- Locally, `Aspire:Features:WebAnalytics=true` on the AppHost adds Umami and gives this site its connection string.

## Addresses and redirects

| Request | Answer |
| --- | --- |
| A page without a culture (`/`, `/gallery`) | 302 to the remembered or `Accept-Language` culture, else `/en/...` (`Vary: Accept-Language, Cookie`) |
| A culture in another spelling (`/EN/gallery`) | 301 to `/en/gallery` |
| `/Error`, `/health`, `/alive`, `/catalog/media/...` and files (`/robots.txt`, `/theme.css`) | Not localized |

## SharedKernel building blocks

- `PandaBear.SharedKernel.Blazor.Site`: `SiteHeader`, `LanguageSwitcher`, `SiteFooter`, `Hero`, `Section`,
  `Card`/`CardGrid`, `ButtonLink`, `PageHead` and `site.css`.
- `PandaBear.SharedKernel.AspNetCore.Localization`: `UseCulturePathRedirect` (also the 301 for a culture in another spelling),
  `UsePathRequestLocalization`, `MapCultureChoice`, `AddCultureChoiceCookie`, `CulturePath`.
- `PandaBear.SharedKernel.AspNetCore.Seo`: `MapRobotsTxt`, `SitemapXmlSerializer` with `SitemapAlternate`.
- `PandaBear.SharedKernel.AspNetCore.Consent` and `PandaBear.SharedKernel.Blazor.Consent`: `AddConsent`, `UseConsent`,
  `MapConsent`, `ConsentBanner`, `ConsentPreferences`, `CookiePolicyTable`, `AddOperatorProfile`, `PrivacyNotice`,
  `OperatorIdentification`, `GoogleTag`, `MetaPixel` and `TagContentSecurityPolicy`.
- `PandaBear.SharedKernel.AspNetCore.WebAnalytics` and `PandaBear.SharedKernel.AspNetCore.Conversions`: `AddPageViews().AddUmami()`
  and `AddConversions().AddGa4().AddMeta()`.
- `PandaBear.SharedKernel.HttpCaching.AspNetCore`: `UseDefaultPublicCaching` makes successful anonymous pages public for
  60 seconds; failures, the not-found page and `/Error` are `no-store`.

`TourImageRenditions` maps Catalog images to the site's named media route and supplies responsive sources to the
shared hero and image grid. Tour cards use `Card` with one JPEG rendition of at least 640 pixels when available.

The layout uses the shared `SkipLink`, which targets `#main-content` on the current path and query with `target="_top"`.
See [search metadata and web accessibility](../../docs/testing/WEB_QUALITY.md) for the checks.
