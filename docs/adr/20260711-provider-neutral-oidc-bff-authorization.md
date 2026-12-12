# ADR-049: Provider-Neutral OIDC BFF Authorization

**Status**: Accepted — 2026-07-11

## Context

Management browser sessions must not expose bearer or refresh tokens. The Admin, Catalog and
Branding APIs need a common, fail-closed authentication baseline while keeping the public Catalog
and Branding reads anonymous. The production identity provider must remain replaceable.

## Decision

- Use standards-based OIDC and OAuth 2.0. Management Web is a backend for frontend: it keeps the
  delegated tokens in a protected server-side store and gives the browser only a session cookie.
- APIs accept delegated bearer access tokens with exactly one intended audience each: `admin-api`,
  `catalog-api` or `branding-api`. Co-hosting an API in another host adds no broad audience.
- Management never forwards its sign-in token. For each backend call it exchanges that token
  through RFC 8693 token exchange for the exact API audience and sends only the exchanged token.
- The validated `roles` claim is mapped centrally into application-owned `permission` claims, and
  policies check permissions, never a raw provider role. `Admin` receives every permission of a
  boundary; `Operator` receives that boundary's non-sensitive operational permissions.
- An authenticated fallback policy applies everywhere. Only reviewed health probes, `robots.txt`,
  and the public Catalog and Branding reads are anonymous.
- OIDC bearer validation, permission mapping and API boundaries stay provider-neutral. Token
  exchange is implemented for Keycloak only (`Authentication:TokenExchange:Provider=Keycloak`);
  another exchange provider needs its own implementation and decision.

The cookie flags, token store, sign-out fence, bearer validation rules and failure responses are
maintained in the [security baseline](../security/security-baseline.md#browser-session-and-api-tokens).

## Consequences

- No token reaches the browser, and a stolen API token is valid for one audience only.
- Deployments must provision the PostgreSQL security schema and its least-privilege role, Data
  Protection key encryption, expiry cleanup, Keycloak-compatible OIDC secrets and the token
  exchange settings outside source control.
- Each backend call can need a token exchange round trip; exchanged tokens are cached per login
  session and audience to bound that cost.
- Replacing Keycloak in production requires a new token exchange implementation even though the
  rest of the authentication stack is provider-neutral.

## Alternatives Considered

1. **Tokens in the browser (public SPA client).** Rejected: bearer and refresh tokens would be
   exposed to script running in the page.
2. **Forward the sign-in token to every API, or accept several audiences per API.** Rejected: one
   token would be valid at every API, so a leak at one boundary would open all of them.
3. **Authorize on provider roles directly.** Rejected: policies would couple to one provider's
   role names instead of the application's permissions.

## Links

- [Architecture Decisions Index](../ARCHITECTURE_DECISIONS.md)
- [Security baseline](../security/security-baseline.md#browser-session-and-api-tokens)
- [Configuration](../CONFIGURATION.md)
- [API client boundaries](../API_CLIENT_BOUNDARIES.md)
- Related: [ADR-040: Branding Module Co-hosting and State Distribution](20260724-branding-module-co-hosting-and-state-distribution.md)
- [RFC 8693: OAuth 2.0 Token Exchange](https://www.rfc-editor.org/rfc/rfc8693)
