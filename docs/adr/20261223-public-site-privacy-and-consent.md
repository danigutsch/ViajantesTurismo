# ADR-050: Privacy and consent on the public and management sites

## Status

Accepted, 2026-12-23. The privacy notice text is a draft until the company and a lawyer approve it.

## Context

The company that runs the public site is established in Portugal, so Portuguese and European Union
law come first. The public site can measure visits with a self-hosted Umami, and the business wants
Google Analytics and Meta advertising measurement available without a code change.

The sources read for this decision, as the privacy and consent guide of the SharedKernel repository
(`docs/privacy-and-consent.md`) cites them:

- **Lei n.º 41/2004, Art. 5.º.** Storing information on the visitor's device, or reading information
  from it, needs prior consent given on clear and complete information. The two exemptions are
  storage or access whose only purpose is to carry out the transmission, and what is strictly
  necessary for a service the visitor expressly asked for. The law names no exemption for audience
  measurement.
- **EDPB Guidelines 2/2023, version 2.0.** Art. 5(3) of the ePrivacy Directive is not limited to
  cookies. Relying on protocol data such as the `User-Agent` header can lead to its application
  (paragraph 43), and so can access to an IP address that originates from the visitor's equipment
  (paragraph 55). That the article applies does not by itself mean that consent is needed
  (paragraph 56). Tracking pixels and links fall under it (paragraphs 47 to 51).
- **GDPR Art. 7(1) and Art. 13.** The controller must be able to demonstrate consent, and tells the
  visitor who it is, what it processes, why, on what basis, who receives the data, how long it is
  kept and which rights the visitor has.

Where a source leaves room, the cautious reading applies.

## Decision

Public Web and Management Web declare every cookie and data flow in the SharedKernel privacy catalog
and run the SharedKernel consent packages. The catalog is the single source of the cookie policy
table, the consent banner and the cookie audit that fails a Development or test request that sets an
undeclared cookie.

- **Nothing is on by default.** Each measurement feature turns on by configuration alone and the
  repository holds no identifier of a third party. Without any of them the site sets no cookie until
  the visitor posts a form, shows no banner and keeps a `'self'`-only content security policy.
- **Umami page views ask for consent** in the Analytics category. Per-visit rows are kept for
  13 months; anonymous daily totals are kept without a limit. The privacy notice states both.
  Umami turns on when `ConnectionStrings:umami` is present.
- **Google tag in Basic consent mode only.** No Google script, cookie or request exists before the
  visitor consents to Analytics. Advanced mode, which sends cookieless pings before consent, is not
  used. `PublicWeb:Privacy:GoogleTag:MeasurementId` turns the tag on.
- **Meta Pixel after Marketing consent only.** `PublicWeb:Privacy:MetaPixel:PixelId` turns it on.
- **Server-side conversions** to Google Analytics and Meta turn on with `ConnectionStrings:ga4` and
  `ConnectionStrings:meta` and follow the same categories.
- **The consent cookie** is unsigned, lasts 182 days and carries the catalog version, so a change to
  the declarations asks every visitor again. The cookie is not proof of consent: proof is a
  server-side record, which needs a store whose retention and legal basis the company decides.
- **A culture cookie**, when the site remembers a language choice, is a session cookie, strictly
  necessary, and set only when the visitor switches language explicitly. Arriving on a localized
  address sets nothing.
- **The controller's details** (legal name, NIPC, postal address, privacy e-mail) come from
  `PublicWeb:Privacy:Controller`. Public Web refuses to start outside Development without them, and
  the repository contains no company data.
- **The cookie policy and the privacy notice** exist in English and Portuguese. The cookie policy
  renders the catalog, so it cannot drift from what the site does, and carries the form that changes
  or withdraws consent. The supervisory authority the notice names is the CNPD.
- **Management Web** uses only strictly necessary cookies (the staff session, the sign-in exchange
  and antiforgery), declares them and shows no banner.
- **Local development** gets Umami through the AppHost switch `Aspire:Features:WebAnalytics=true`.
  Its containers have the session lifetime and no volume.

## Consequences

- A page that renders by consent state is never offered to shared caches, which costs the public
  cache for visitors of a site with a measurement feature on.
- With a tag configured the content security policy carries a nonce per response and admits the
  hosts of the configured tags only.
- Fewer visits are measured than with a no-consent reading of Umami, and Google's behavioural
  modelling of unconsented visits is unavailable in Basic mode.
- Turning on Google or Meta sends personal data outside the European Union after consent; the
  notice lists the recipients and the transfer from the catalog, and the transfer wording needs the
  lawyer's review.
- Any new cookie needs a declaration first, or the cookie audit fails the tests.

## Alternatives

- **Umami without consent.** Rejected: Portuguese law names no measurement exemption and the EDPB
  paragraphs above do not confirm that server-side reading of protocol data falls outside
  Art. 5(3). The French exemption for audience measurement is French practice.
- **Google Advanced consent mode.** Rejected: it contacts Google before consent.
- **A signed consent cookie as proof.** Rejected: a signature shows that the server wrote the cookie,
  not that a person consented; a forged unsigned cookie only changes what the forger's own visit
  receives.
- **A persistent culture cookie set on every localized page.** Rejected: a language preference is
  exempt only when the visitor asked for it and for a session or a short time.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [Public Web](../../src/ViajantesTurismo.Public.Web/README.md#privacy-and-consent)
- [Configuration standards](../CONFIGURATION.md)
- [Web frontends by audience, not by bounded context](20260523-web-frontends-by-audience-not-by-bounded-context.md)
