# ADR-050: Privacy and consent on the public and management sites

## Status

Accepted, 2026-12-23. Each operator has the privacy notice reviewed by a lawyer before its site goes
live.

## Context

The product is deployed by operators of different sizes in different jurisdictions. The public site
can measure visits with a self-hosted Umami, and Google Analytics and Meta advertising measurement
are available without a code change. What a site has to ask, state and name depends on the operator's
law, size and facts, which the code cannot know.

The sources read for this decision, as the privacy and consent guide of the SharedKernel repository
(`docs/privacy-and-consent.md`) cites them, serve as the cautious reference reading:

- **ePrivacy Directive, Art. 5(3), as transposed nationally.** Storing information on the visitor's
  device, or reading information from it, needs prior consent given on clear and complete
  information. The two exemptions are storage or access whose only purpose is to carry out the
  transmission, and what is strictly necessary for a service the visitor expressly asked for. The
  article names no exemption for audience measurement.
- **EDPB Guidelines 2/2023, version 2.0.** Art. 5(3) is not limited to cookies. Relying on protocol
  data such as the `User-Agent` header can lead to its application (paragraph 43), and so can access
  to an IP address that originates from the visitor's equipment (paragraph 55). That the article
  applies does not by itself mean that consent is needed (paragraph 56). Tracking pixels and links
  fall under it (paragraphs 47 to 51).
- **GDPR Art. 7(1) and Art. 13.** The controller must be able to demonstrate consent, and tells the
  visitor who it is, what it processes, why, on what basis, who receives the data, how long it is
  kept and which rights the visitor has.
- **LGPD Art. 9 and Art. 18.** The visitor is told the purpose, duration, controller, sharing and
  rights of the processing, and which rights can be exercised against the controller.

Where a source leaves room, the cautious reading applies.

## Decision

Public Web and Management Web declare every cookie and data flow in the SharedKernel privacy catalog
and run the SharedKernel consent packages. The catalog is the single source of the cookie policy
table, the consent banner, the processing the privacy notice lists and the cookie audit that fails a
Development or test request that sets an undeclared cookie.

- **Every operator fact and every legal condition is a setting.** The `OperatorProfile` section
  holds the controller, the identification lines, the officer, the representative, the authorities,
  the applicable rights, the legal basis of each processing that needs no consent, the safeguards of
  transfers and the retention of other data. The operator answers a condition by setting a section or
  leaving it out. Public Web refuses to start outside Development while a required setting is
  missing, and the repository contains no operator's data.
- **Nothing is on by default.** Each measurement feature turns on by configuration alone and the
  repository holds no identifier of a third party. Without any of them the site sets no cookie until
  the visitor posts a form, shows no banner and keeps its content security policy to the site itself.
- **Umami page views ask for consent** in the Analytics category. Per-visit rows are kept for
  13 months; anonymous daily totals are kept without a limit. The privacy notice states both. The
  operator enforces the period in Umami's database. Umami turns on when `ConnectionStrings:umami` is
  present.
- **Google tag in Basic consent mode only.** No Google script, cookie or request exists before the
  visitor consents to Analytics. Advanced mode, which sends cookieless pings before consent, is not
  used. `PublicWeb:Privacy:GoogleTag:MeasurementId` turns the tag on.
- **Meta Pixel after Marketing consent only.** `PublicWeb:Privacy:MetaPixel:PixelId` turns it on.
- **Server-side conversions** to Google Analytics and Meta turn on with `ConnectionStrings:ga4` and
  `ConnectionStrings:meta` and follow the same categories.
- **The consent cookie** is unsigned, lasts 182 days and carries the catalog version, so a change to
  the declarations asks every visitor again. The cookie is not proof of consent: proof is a
  server-side record, which needs a store whose retention and legal basis the operator decides.
- **The culture cookie** is a session cookie, strictly necessary, and set only when the visitor
  switches language explicitly. Arriving on a localized address sets nothing. The switch is a form
  post that the framework's cross-origin check protects. It carries no antiforgery token, because the
  token's cookie would be set on every page and keep every page out of shared caches.
- **The cookie policy and the privacy notice** exist in English and Brazilian Portuguese, the
  languages of the site. Both render the catalog, so they cannot drift from what the site does. The
  cookie policy carries the form that changes or withdraws consent.
- **Management Web** uses only strictly necessary cookies (the staff session, the sign-in exchange
  and antiforgery), declares them and shows no banner.
- **Local development** gets Umami through the AppHost switch `Aspire:Features:WebAnalytics=true`.
  Its containers have the session lifetime and no volume.

## Consequences

- A deployment has to supply the operator profile before its first start.
- A page that renders by consent state is never offered to shared caches, which costs the public
  cache for visitors of a site with a measurement feature on.
- With a tag configured the content security policy carries a nonce per response and admits the
  hosts of the configured tags only.
- Fewer visits are measured than with a no-consent reading of Umami, and Google's behavioural
  modelling of unconsented visits is unavailable in Basic mode.
- Turning on Google or Meta can send personal data to other countries after consent. The site starts
  only when the profile states a safeguard for each recipient outside the operator's regions.
- A declaration has one text, in English, and the Portuguese pages translate it. A processing that the
  site declares itself needs its Portuguese text in the site.
- Any new cookie needs a declaration first, or the cookie audit fails the tests. A new processing
  that needs no consent also needs a legal basis in the profile of every deployment.

## Alternatives

- **Umami without consent.** Rejected: the directive names no measurement exemption and the EDPB
  paragraphs above do not confirm that server-side reading of protocol data falls outside
  Art. 5(3). National exemptions for audience measurement do not hold for every operator.
- **Google Advanced consent mode.** Rejected: it contacts Google before consent.
- **A signed consent cookie as proof.** Rejected: a signature shows that the server wrote the cookie,
  not that a person consented; a forged unsigned cookie only changes what the forger's own visit
  receives.
- **A persistent culture cookie set on every localized page.** Rejected: a language preference is
  exempt only when the visitor asked for it and for a session or a short time.
- **Operator details or jurisdiction rules in code.** Rejected: they differ between operators and
  change without a release of the product.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [Public Web](../../src/ViajantesTurismo.Public.Web/README.md#privacy-and-consent)
- [Configuration standards](../CONFIGURATION.md)
- [Web frontends by audience, not by bounded context](20260523-web-frontends-by-audience-not-by-bounded-context.md)
