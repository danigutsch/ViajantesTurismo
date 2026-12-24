# Configuration Standards

This document separates production runtime configuration from library options, local AppHost
orchestration values, and test/tooling settings.

## Production runtime configuration

Production operators should start here. This table is the canonical list of app settings that may be
overridden per environment. Settings owned by SharedKernel packages (for example the S3 object store and ClamAV scanner
options) are bound by those packages; this list names the sections and the keys the application documents.

| Key | Default | Unit/range | Safe to log | Consumed by | Notes |
| --- | --- | --- | --- | --- | --- |
| `AllowedHosts` | None outside Development; `*` in Development | Semicolon-separated host names without ports; `*.example.test` matches subdomains only | Yes | Admin API, Catalog API, Management Web, Public Web | Host names the ASP.NET Core host filter accepts in the `Host` header; other requests get `400`. Outside Development startup fails when it is missing, empty or contains `*`, `0.0.0.0` or `[::]`, unless `Security:HostFiltering:AllowAnyHost` is `true`. See the [security baseline](security/security-baseline.md#host-header-filtering). |
| `Authentication:Authority` | None; required | Absolute HTTPS OIDC authority URI; HTTP only with the explicit Development override | Yes | Management Web, Admin API, Catalog API | Deployment-provided OIDC authority. Management Web uses it for the BFF sign-in and token exchange; the APIs use it to validate bearer tokens. |
| `Authentication:Issuer` | None; required | Absolute HTTPS issuer URI; HTTP only with the explicit Development override | Yes | Management Web, Admin API, Catalog API | Expected issuer for Management OIDC validation and for API bearer validation. |
| `Authentication:ClientId` | None; required | Non-empty string | Yes | `ViajantesTurismo.Management.Web` | Confidential OIDC client identifier used for Management sign-in and token exchange. |
| `Authentication:ClientSecret` | None; required secret | Non-empty string | No | `ViajantesTurismo.Management.Web` | Confidential OIDC client secret used for Management sign-in and token exchange. |
| `Authentication:DataProtection:CertificatePath` | None; required outside Development | Path to the PKCS#12 certificate that encrypts the shared Data Protection key ring | No | `ViajantesTurismo.Management.Web` | Deployment-provided certificate path; startup fails outside Development when absent. |
| `Authentication:DataProtection:CertificatePassword` | None; required secret outside Development | Non-empty string | No | `ViajantesTurismo.Management.Web` | Password for the Data Protection key-encryption certificate. |
| `Authentication:AllowHttpDevelopmentAuthority` | `false` | Boolean; honored only in Development | Yes | Management Web, Admin API, Catalog API | Lets a Development host use an HTTP authority. The local AppHost sets it for its Keycloak container. |
| `Admin:Authorization:RolePermissions:{role}:{n}` | None; the built-in map applies | Admin API permission name, one per index | Yes | Admin API | The permissions each role grants. A configured map replaces the built-in one. See [role to permission maps](#role-to-permission-maps). |
| `Catalog:Authorization:RolePermissions:{role}:{n}` | None; the built-in map applies | Catalog API permission name, one per index | Yes | Catalog API | The same for the Catalog API. |
| `Branding:Authorization:RolePermissions:{role}:{n}` | None; the built-in map applies | Branding permission name, one per index | Yes | Catalog API | The same for the Branding routes, which the Catalog API hosts. |
| `AI:ImageText:LiteLlm:Endpoint` | None | Absolute HTTPS URI; HTTP only in Development | Yes | Catalog API and worker | LiteLLM-compatible provider for accessibility drafts. The provider key travels to it. |
| `AI:ImageText:LiteLlm:ApiKey` | None | Provider key | No | Catalog API and worker | Supply it from the deployment's secret store. |
| `AI:ImageText:LiteLlm:Model` | None | Model name | Yes | Catalog API and worker | Requested model. |
| `AI:ImageText:LiteLlm:ChatCompletionsPath` | `/v1/chat/completions` | Path relative to the endpoint root | Yes | Catalog API and worker | Chat-completions route on the provider. |
| `Catalog:MediaObjectStorage:S3:*` | None; required outside Development | `Endpoint`, `AuthenticationRegion`, `ForcePathStyle`, `Bucket`, `AutoProvisionBucket`, `PublicBaseUri`, plus `AccessKey` and `SecretKey` as secrets | Not the keys | Catalog API and worker | Durable media object store. Without the section only Development and OpenAPI generation start, with local file storage. See [media cloud storage](media-cloud-storage.md#configuration). |
| `Catalog:MediaStorage:RootPath` and `:PublicBaseUri` | `media` folder next to the application; `/media/` | Path; relative or absolute URI | Yes | Catalog API (Development and OpenAPI generation only) | Local file storage used when no S3 section exists. Not a production setting. |
| `Catalog:MediaUploadValidation:MaxLengthBytes` | 5 MiB (`ContractConstants.MaxMediaUploadBytes`) | Bytes | Yes | Catalog API | Maximum media upload length. |
| `Catalog:MediaUploadValidation:MaxDecodedWidth`, `:MaxDecodedHeight` | 8000, 8000 | Pixels | Yes | Catalog API | Maximum decoded image dimensions. |
| `Catalog:MediaUploadValidation:MaxDecodedPixelCount` | 40000000 | Pixels | Yes | Catalog API | Maximum decoded pixel count. |
| `Catalog:MediaUploadValidation:AllowedExtensionsByContentType` | `image/jpeg` (`.jpg`, `.jpeg`), `image/png` (`.png`), `image/webp` (`.webp`), `image/avif` (`.avif`) | Content type to extension list | Yes | Catalog API | Accepted upload types. |
| `DatabaseObservability:PostgreSqlIndexHealth:Enabled` | `false` | Boolean | Yes | `ViajantesTurismo.DatabaseObservability` | Turns on index-health polling; it reads the `admin-index-health` and `catalog-index-health` connection strings. |
| `DatabaseObservability:PostgreSqlIndexHealth:PollingInterval` | `01:00:00` | .NET `TimeSpan` | Yes | `ViajantesTurismo.DatabaseObservability` | How often index health is polled. |
| `DatabaseObservability:PostgreSqlIndexHealth:CommandTimeout` | `00:00:30` | .NET `TimeSpan` | Yes | `ViajantesTurismo.DatabaseObservability` | Timeout of each index-health query. |
| `Operations:Dashboard:MaximumCounts:{metric}` | None; no limit | Non-negative integer per metric key; startup fails on a negative value | Yes | `ViajantesTurismo.Management.Web` | Optional limits for the Operations dashboard. Metric keys are listed in [production readiness](operations/production-readiness.md#management-operations-overview). |
| `Payments:Enabled` | `false` | Boolean | Yes | Admin API | Turns the payment workflows on. Needs the protection settings below. |
| `Payments:BusinessTimeZone` | None | Time zone identifier | Yes | Admin API | Decides the business date of payment records. |
| `Payments:Protection:KeyDirectory` | None | Existing absolute directory | No | Admin API | Persistent key ring of the payment data protection. Startup fails when payments are enabled and it is missing. |
| `Payments:Protection:CertificatePath` | None | Absolute PKCS#12 path | No | Admin API | Certificate that protects the key ring. |
| `Payments:Protection:CertificatePassword` | None | Password | No | Admin API | Password of that certificate. |
| `Payments:Protection:PreviousCertificates:N:Path` and `:Password` | None | Path and password, one pair per index | No | Admin API | Earlier certificates retained so older keys can still be read. See [payments](payments.md). |
| `Security:Cors:AllowedOrigins:N` | None; cross-origin browser access is denied | HTTPS origin, one per index | Yes | Admin API, Catalog API | Origins allowed to call the APIs from a browser. See the [security baseline](security/security-baseline.md#cors). |
| `Documents:DispositionHistory:Signing:KeyId` | None; required outside Development | 1 to 64 letters, digits, dots, hyphens or underscores | Yes | `ViajantesTurismo.Admin.Api` | Names the key that signs disposition history exports; each export records it. Startup fails outside Development when the key is absent or malformed. See the [restore runbook](operations/document-retention-and-legal-hold.md#operator-surface). |
| `Documents:DispositionHistory:Signing:Key` | None; required secret outside Development | Base64 of at least 32 random bytes | No | `ViajantesTurismo.Admin.Api` | HMAC-SHA-256 key for disposition history exports. Supply it from the deployment's secret store and keep it apart from the database, its backups and the export files. A restored environment needs the same key to replay an export. |
| `Documents:DispositionHistory:Signing:VerificationKeys:{n}:KeyId` and `:Key` | None | Same formats as the signing key; identifiers must be distinct | `KeyId` yes, `Key` no | `ViajantesTurismo.Admin.Api` | Earlier keys that only verify exports, so the signing key can be rotated. |
| `Maintenance:Enabled` | `false` | Boolean | Yes | Admin API, Catalog API, Management Web, Public Web | Read at startup. See the [planned maintenance runbook](operations/production-readiness.md#planned-maintenance). |
| `OperatorProfile:LegalName`, `:PostalAddress` and `:Email` | None; required outside Development | Text; `Email` is an e-mail address | Yes | `ViajantesTurismo.Public.Web` | The controller the privacy notice names and the address that answers privacy requests. |
| `OperatorProfile:Identification:{n}:Label` and `:Value` | None | Text; both parts when a line is present | Yes | `ViajantesTurismo.Public.Web` | Company details that the operator's law asks a site to show. The privacy notice and the footer of every page show them in order; without a line neither shows a block. |
| `OperatorProfile:Regions:{n}` | None; one required outside Development | Region name as a recipient declares it | Yes | `ViajantesTurismo.Public.Web` | Where a recipient is no international transfer. |
| `OperatorProfile:Regimes:{n}` | None; one required outside Development | `Gdpr` or `Lgpd` | Yes | `ViajantesTurismo.Public.Web` | Which lists of rights the notice shows. |
| `OperatorProfile:SupervisoryAuthorities:{n}:Name`, `:ComplaintAddress` and `:Region` | None; one entry with `Name` and `ComplaintAddress` required outside Development | `ComplaintAddress` is an absolute `https` address; `Region` is optional | Yes | `ViajantesTurismo.Public.Web` | Who takes complaints. |
| `OperatorProfile:LegalBases:{n}:Feature`, `:Basis` and `:Interest` | None; an entry each for `Antiforgery`, `Consent`, `Localization` and `Page delivery` required outside Development | `Basis` is `LegitimateInterests`, `Contract` or `LegalObligation`; `Interest` is required with `LegitimateInterests` | Yes | `ViajantesTurismo.Public.Web` | The legal basis of each processing that needs no consent. |
| `OperatorProfile:Transfers:{n}:Processor` or `:Region`, `:Safeguard` and `:CopyAddress` | None; outside Development required for each configured third-party recipient outside `Regions` | `Processor` is the recipient as the notice names it, such as `Google LLC`; `Safeguard` is `AdequacyDecision`, `StandardContractualClauses` or `Consent` | Yes | `ViajantesTurismo.Public.Web` | The safeguard of an international transfer and, optionally, where to obtain a copy. |
| `OperatorProfile:DataProtectionOfficer:Name` and `:Email` | None | `Email` is required when the section is present | Yes | `ViajantesTurismo.Public.Web` | The data protection officer, for an operator that has one. |
| `OperatorProfile:Representative:Name`, `:PostalAddress` and `:Email` | None | All three when the section is present | Yes | `ViajantesTurismo.Public.Web` | The representative, for an operator that needs one. |
| `OperatorProfile:ServerLogRetention` | None; the notice has no line about server logs | [Period](#operator-profile-periods), such as `30.00:00:00` or `P6M` | Yes | `ViajantesTurismo.Public.Web` | How long server logs are kept. |
| `OperatorProfile:Retention:{n}:Label` and `:Period` | None | `Period` is a [period](#operator-profile-periods), such as `P5Y`; both parts when an entry is present | Yes | `ViajantesTurismo.Public.Web` | How long other data is kept that no feature declares. |
| `OperatorProfile:Localized:{culture}:...` | None; the texts of the profile apply | `en-US`, `pt-BR` or a parent culture; only texts and links can differ | Yes | `ViajantesTurismo.Public.Web` | Texts of the profile on the pages in one language. An invalid key or value fails startup in every environment. |
| `PublicWeb:Privacy:GoogleTag:MeasurementId` | None; the Google tag is off | Google Analytics measurement id | Yes | `ViajantesTurismo.Public.Web` | Turns on the Google tag in Basic consent mode after Analytics consent. See [Public Web](../src/ViajantesTurismo.Public.Web/README.md#privacy-and-consent). |
| `PublicWeb:Privacy:MetaPixel:PixelId` | None; the Meta Pixel is off | Meta Pixel id | Yes | `ViajantesTurismo.Public.Web` | Turns on the Meta Pixel after Marketing consent. |
| `ConnectionStrings:umami` | None; no page view is recorded | `Endpoint=<Umami address>;WebsiteId=<id>` | Yes | `ViajantesTurismo.Public.Web` | Sends server-side page views to a self-hosted Umami after Analytics consent. |
| `ConnectionStrings:ga4` | None; no conversion is sent | `MeasurementId=<id>;ApiSecret=<secret>` | No | `ViajantesTurismo.Public.Web` | Server-side conversions to Google Analytics. Supply it from the deployment's secret store. |
| `ConnectionStrings:meta` | None; no conversion is sent | `DatasetId=<id>;AccessToken=<token>` | No | `ViajantesTurismo.Public.Web` | Server-side conversions to Meta. Supply it from the deployment's secret store. |
| `PublicWeb:Sitemap:CanonicalOrigin` | None in production | Absolute `http` or `https` origin without path, query, fragment, or userinfo | Yes | `ViajantesTurismo.Public.Web` | Emits canonical absolute URLs in public `/sitemap.xml`, `/robots.txt`, and the canonical, `hreflang`, and OpenGraph links of every page. Local AppHost injects its HTTPS endpoint. |
| `Security:ForwardedHeaders:DirectClientConnections` | `false` | Boolean | Yes | Admin API, Catalog API, Management Web, Public Web | Set to `true` only on a service that clients reach directly, with nothing in front of it that forwards requests. Outside Development each service fails startup until this is `true` or a trusted proxy or network is listed. A value that is not a boolean fails startup. See the [security baseline](security/security-baseline.md#client-address-trust). |
| `Security:ForwardedHeaders:ForwardLimit` | The number of `KnownProxies` entries, else the framework default of 1 | Positive integer | Yes | Admin API, Catalog API, Management Web, Public Web | Number of forwarded hops read from `X-Forwarded-For`. Set it from the hops that append to the header; a network entry does not imply a count. |
| `Security:ForwardedHeaders:KnownNetworks:N` | None | CIDR network, one per index | Yes | Admin API, Catalog API, Management Web, Public Web | Networks of the components allowed to supply the client address and scheme in forwarded headers. |
| `Security:ForwardedHeaders:KnownProxies:N` | None | IP address, one per index | Yes | Admin API, Catalog API, Management Web, Public Web | Addresses of the components allowed to supply the client address and scheme in forwarded headers. Without an entry here or in `KnownNetworks`, forwarded headers are accepted from loopback only. |
| `Security:HostFiltering:AllowAnyHost` | `false` | Boolean | Yes | Admin API, Catalog API, Management Web, Public Web | Set to `true` only when another component validates the `Host` header before requests reach the service. It lets the service start outside Development with an `AllowedHosts` value that accepts every host. A value that is not a boolean fails startup. |
| `Security:RateLimiting:SignIn:PermitsPerMinute` | `60` | Integer from 1 to 6000 | Yes | `ViajantesTurismo.Management.Web` | Sign-in starts one remote address may make per minute. Startup fails outside the range. Every page an anonymous browser opens spends one start, so raise it when many staff share one address. See the [security baseline](security/security-baseline.md#rate-limiting). |
| `ServiceDefaults:AllowedServiceSchemes:N` | Empty: every scheme in Development, `https` only in any other environment | URI scheme name, one per index | Yes | Every service that resolves another service by name: Management Web and Public Web today | Schemes a service name such as `https+http://catalog-api` may resolve to. Outside Development an unset list never falls back to `http`. List `https` and `http` only where traffic between services is encrypted outside the application. The list replaces the default in every environment. See the [security baseline](security/security-baseline.md#service-to-service-schemes). |
| `ServiceDefaults:HealthCacheDuration` | `00:00:00` | .NET `TimeSpan`; zero or greater | Yes | Admin API, Catalog API, Management Web, Public Web | How long one health report answers later requests to the same endpoint. Zero runs the checks for every request. Keep it shorter than the failure threshold of whatever probes the service. |
| `ServiceDefaults:HealthHosts:N` | Empty: every host | Host pattern, one per index, such as `internal.example.test` or `*:8081` | Yes | Admin API, Catalog API, Management Web, Public Web | `/health` and `/alive` match only requests for these hosts. The client writes the `Host` header, so this restricts the endpoints only where a component in front of the service fixes or filters that header. |
| `ServiceDefaults:HealthPorts:N` | Empty: every listener | Port from 1 to 65535, one per index | Yes | Admin API, Catalog API, Management Web, Public Web | `/health` and `/alive` answer only requests that arrived on one of these local ports; other requests get `404`. Use it with a second listener that only probes can reach. See the [security baseline](security/security-baseline.md#health-endpoint-exposure). |

Environment variable form:

| Key | Environment variable |
| --- | --- |
| `AllowedHosts` | `AllowedHosts` |
| `Authentication:Authority` | `Authentication__Authority` |
| `Authentication:Issuer` | `Authentication__Issuer` |
| `Authentication:ClientId` | `Authentication__ClientId` |
| `Authentication:ClientSecret` | `Authentication__ClientSecret` |
| `Authentication:DataProtection:CertificatePath` | `Authentication__DataProtection__CertificatePath` |
| `Authentication:DataProtection:CertificatePassword` | `Authentication__DataProtection__CertificatePassword` |
| `Authentication:AllowHttpDevelopmentAuthority` | `Authentication__AllowHttpDevelopmentAuthority` |
| `Admin:Authorization:RolePermissions:Reader:0` | `Admin__Authorization__RolePermissions__Reader__0` |
| `Catalog:Authorization:RolePermissions:Operator:0` | `Catalog__Authorization__RolePermissions__Operator__0` |
| `Branding:Authorization:RolePermissions:Operator:0` | `Branding__Authorization__RolePermissions__Operator__0` |
| `AI:ImageText:LiteLlm:Endpoint` | `AI__ImageText__LiteLlm__Endpoint` |
| `AI:ImageText:LiteLlm:ApiKey` | `AI__ImageText__LiteLlm__ApiKey` |
| `AI:ImageText:LiteLlm:Model` | `AI__ImageText__LiteLlm__Model` |
| `AI:ImageText:LiteLlm:ChatCompletionsPath` | `AI__ImageText__LiteLlm__ChatCompletionsPath` |
| `Catalog:MediaObjectStorage:S3:*` | `Catalog__MediaObjectStorage__S3__*` |
| `Catalog:MediaUploadValidation:MaxLengthBytes` | `Catalog__MediaUploadValidation__MaxLengthBytes` |
| `DatabaseObservability:PostgreSqlIndexHealth:Enabled` | `DatabaseObservability__PostgreSqlIndexHealth__Enabled` |
| `Operations:Dashboard:MaximumCounts:{metric}` | `Operations__Dashboard__MaximumCounts__{metric}` |
| `Payments:Enabled` | `Payments__Enabled` |
| `Payments:BusinessTimeZone` | `Payments__BusinessTimeZone` |
| `Payments:Protection:KeyDirectory` | `Payments__Protection__KeyDirectory` |
| `Payments:Protection:CertificatePath` | `Payments__Protection__CertificatePath` |
| `Payments:Protection:CertificatePassword` | `Payments__Protection__CertificatePassword` |
| `Security:Cors:AllowedOrigins:N` | `Security__Cors__AllowedOrigins__N` |
| `Documents:DispositionHistory:Signing:KeyId` | `Documents__DispositionHistory__Signing__KeyId` |
| `Documents:DispositionHistory:Signing:Key` | `Documents__DispositionHistory__Signing__Key` |
| `Documents:DispositionHistory:Signing:VerificationKeys:0:KeyId` | `Documents__DispositionHistory__Signing__VerificationKeys__0__KeyId` |
| `Documents:DispositionHistory:Signing:VerificationKeys:0:Key` | `Documents__DispositionHistory__Signing__VerificationKeys__0__Key` |
| `Maintenance:Enabled` | `Maintenance__Enabled` |
| `OperatorProfile:LegalName` | `OperatorProfile__LegalName` |
| `OperatorProfile:PostalAddress` | `OperatorProfile__PostalAddress` |
| `OperatorProfile:Email` | `OperatorProfile__Email` |
| `OperatorProfile:Identification:0:Label` | `OperatorProfile__Identification__0__Label` |
| `OperatorProfile:Identification:0:Value` | `OperatorProfile__Identification__0__Value` |
| `OperatorProfile:Regions:0` | `OperatorProfile__Regions__0` |
| `OperatorProfile:Regimes:0` | `OperatorProfile__Regimes__0` |
| `OperatorProfile:SupervisoryAuthorities:0:Name` | `OperatorProfile__SupervisoryAuthorities__0__Name` |
| `OperatorProfile:SupervisoryAuthorities:0:ComplaintAddress` | `OperatorProfile__SupervisoryAuthorities__0__ComplaintAddress` |
| `OperatorProfile:LegalBases:0:Feature` | `OperatorProfile__LegalBases__0__Feature` |
| `OperatorProfile:LegalBases:0:Basis` | `OperatorProfile__LegalBases__0__Basis` |
| `OperatorProfile:LegalBases:0:Interest` | `OperatorProfile__LegalBases__0__Interest` |
| `OperatorProfile:Transfers:0:Processor` | `OperatorProfile__Transfers__0__Processor` |
| `OperatorProfile:Transfers:0:Safeguard` | `OperatorProfile__Transfers__0__Safeguard` |
| `OperatorProfile:ServerLogRetention` | `OperatorProfile__ServerLogRetention` |
| `OperatorProfile:Localized:pt-BR:PostalAddress` | `OperatorProfile__Localized__pt-BR__PostalAddress` |
| `PublicWeb:Privacy:GoogleTag:MeasurementId` | `PublicWeb__Privacy__GoogleTag__MeasurementId` |
| `PublicWeb:Privacy:MetaPixel:PixelId` | `PublicWeb__Privacy__MetaPixel__PixelId` |
| `ConnectionStrings:umami` | `ConnectionStrings__umami` |
| `ConnectionStrings:ga4` | `ConnectionStrings__ga4` |
| `ConnectionStrings:meta` | `ConnectionStrings__meta` |
| `PublicWeb:Sitemap:CanonicalOrigin` | `PublicWeb__Sitemap__CanonicalOrigin` |
| `Security:ForwardedHeaders:DirectClientConnections` | `Security__ForwardedHeaders__DirectClientConnections` |
| `Security:ForwardedHeaders:ForwardLimit` | `Security__ForwardedHeaders__ForwardLimit` |
| `Security:ForwardedHeaders:KnownNetworks:N` | `Security__ForwardedHeaders__KnownNetworks__N` |
| `Security:ForwardedHeaders:KnownProxies:N` | `Security__ForwardedHeaders__KnownProxies__N` |
| `Security:HostFiltering:AllowAnyHost` | `Security__HostFiltering__AllowAnyHost` |
| `Security:RateLimiting:SignIn:PermitsPerMinute` | `Security__RateLimiting__SignIn__PermitsPerMinute` |
| `ServiceDefaults:AllowedServiceSchemes:N` | `ServiceDefaults__AllowedServiceSchemes__N` |
| `ServiceDefaults:HealthCacheDuration` | `ServiceDefaults__HealthCacheDuration` |
| `ServiceDefaults:HealthHosts:N` | `ServiceDefaults__HealthHosts__N` |
| `ServiceDefaults:HealthPorts:N` | `ServiceDefaults__HealthPorts__N` |

What a deployment outside Development must set on each HTTP service before it starts:

| Decision | Setting |
| --- | --- |
| Which host names the service answers to | `AllowedHosts`, or `Security:HostFiltering:AllowAnyHost` when another component validates the `Host` header |
| Where the client address comes from | `Security:ForwardedHeaders:KnownProxies` or `KnownNetworks` (with `ForwardLimit` for more than one hop), or `Security:ForwardedHeaders:DirectClientConnections` when clients connect directly |
| Which schemes reach other services | Nothing when the other service has an `https` endpoint; `ServiceDefaults:AllowedServiceSchemes` when it is reached over `http` |
| Which key signs disposition history exports (Admin API only) | `Documents:DispositionHistory:Signing:KeyId` and `Key`; see the [restore runbook](operations/document-retention-and-legal-hold.md#operator-surface) |

The three health settings are optional and change nothing until they are set.

The database initializer is not an HTTP service and reads none of these settings. It needs no setting of
its own. The EF Core migrations run before it under a separate login with DDL rights; the initializer's
login only reads and writes rows. In the AppHost model the HTTP services wait for the initializer to
complete, so they do not start against an older schema.

Production configuration rules:

- keep production-overridable settings visible in this section
- document default, unit/range, safety to log, and consuming project
- use `__` for environment variable hierarchy delimiters
- keep secrets out of source-controlled settings files
- validate unsafe values at startup with `ValidateOnStart`

### Operator profile periods

`OperatorProfile:ServerLogRetention` and `OperatorProfile:Retention:{n}:Period` take a positive period. The privacy notice
shows it in the unit in which it is written:

| Value | Privacy notice in English | Privacy notice in Portuguese |
| --- | --- | --- |
| `30.00:00:00` | 30 days | 30 dias |
| `P13M` | 13 months | 13 meses |
| `P5Y` or `P60M` | 5 years | 5 anos |

Months and years are calendar units. `P1Y6M` is 18 months.

### Role to permission maps

The Admin API, the Catalog API and the Branding routes that the Catalog API hosts each turn the roles of a token into
permissions. Without configuration they use the built-in maps: `PermissionsByRole` in
`src/ViajantesTurismo.Admin.Api/AdminAuthorization.cs`, `src/ViajantesTurismo.Catalog.Api/CatalogAuthorization.cs` and
`src/ViajantesTurismo.Branding.AspNetCore/BrandingAuthorization.cs`. The permission names are the constants in the same
files.

A deployment changes a map in its own section. This example lets an Operator publish and takes AI-assisted media
features away:

```json
{
  "Catalog": {
    "Authorization": {
      "RolePermissions": {
        "Admin": [
          "catalog.read",
          "catalog.write",
          "catalog.publish",
          "catalog.photo-rights",
          "media.ai",
          "operations.read"
        ],
        "Operator": ["catalog.read", "catalog.write", "catalog.publish"]
      }
    }
  }
}
```

- A configured map replaces the whole built-in map. A role that it leaves out grants nothing, so list every role.
- Role and permission names are case-sensitive. A role name must equal the role in the token.
- Write the whole map in one configuration source. Sources merge key by key, so an entry that a later source leaves out
  keeps the value of an earlier one.
- Startup fails when a role grants a permission that the API does not define, when no role holds a permission that it
  defines, and when a role holds one text instead of a list. The message names each problem. A release that adds a
  permission therefore stops a deployment with its own map until a role holds the new permission.
- The map is read at startup.
- The map does not change the staff directory. `payment.manage`, `document.hold`, `privacy.subject-request` and
  `staff.manage` also require an active Admin in the directory. While the directory is empty, every role that holds one
  of them passes, so grant them only to the role of the first Admin. See
  [staff roles](security/security-baseline.md#staff-roles-and-two-person-controls).
- The map does not change Management Web, which admits and shows pages by the built-in role names. A role with another
  name can call the APIs but cannot open Management Web, and a page can stay hidden from a role that the API admits.

## Feature flag governance

Feature flags are production runtime configuration only when a current feature needs controlled
rollout, a short-lived operational kill switch, a measured experiment, or a permission/entitlement
switch. Do not add speculative flags, shared flag abstractions, or flag packages before a real toggle
point exists.

Current status: this repository has no active feature flags. Add the first flag only with the feature
that consumes it, not as standalone infrastructure.

Allowed flags:

| Flag kind | Allowed when | Expected lifetime |
| --- | --- | --- |
| Release flag | Code is deployed before broad user release to reduce rollout risk. | Remove in the first cleanup PR after full rollout. |
| Ops flag | Operators need to disable optional high-risk behavior without redeploying. | Keep only while the operational risk remains. |
| Experiment flag | Product needs a measured A/B or cohort test. | Remove after the decision is made. |
| Permission flag | Access is tied to entitlement, internal preview, or beta participation. | Prefer authorization or entitlement modeling when it becomes permanent. |

Prohibited flags:

- domain invariants, validation rules, state transitions, or legal/compliance requirements
- authentication or authorization bypasses
- security, privacy, audit, or data-retention controls that must never be optional
- long-lived product variants without a cleanup owner and removal criteria
- build-time constants, route templates, telemetry names, resource names, and protocol values
- flags in `src/ViajantesTurismo.Admin.Domain`; Domain behavior must stay deterministic

Naming, defaults, ownership, and expiry:

- Use section `FeatureFlags` with PascalCase flag keys, for example
  `FeatureFlags:EnableNewBookingReview`.
- Use environment variables with `__`, for example `FeatureFlags__EnableNewBookingReview`.
- Default release, experiment, and permission flags to `false` unless the safe behavior is
  the enabled path and the PR explains why.
- Default ops kill switches to the safest user-facing behavior, documented in the production table.
- Document every production flag in the production runtime configuration table with owner,
  expiry/removal criteria, consuming service, safe-to-log status, and expected default.
- Name flags for the business behavior being exposed, not the implementation detail being replaced.

Testing requirements:

- Test both disabled and enabled paths for every release, ops, and experiment flag before merge.
- Keep disabled-path tests until the flag is removed so the fallback remains valid.
- Add integration or system coverage when the flag changes routing, persistence, messaging, public
  API shape, authorization, or user-visible workflow.
- Avoid exhaustive cross-product testing for unrelated flags; test interactions only when two flags
  touch the same behavior.
- Update contract or snapshot tests for both states when a flagged endpoint changes public output.

Cleanup rules:

- The PR that adds a flag must state the cleanup trigger: release complete, experiment decision,
  incident closed, or entitlement modeled permanently.
- Remove stale flags by deleting both code paths, configuration rows, test overrides, and deployment
  variables in one focused cleanup PR.
- Prefer deleting the flag over keeping a permanently enabled branch. Permanent behavior belongs in
  normal code or authorization policy, not a release toggle.
- Keep the old safe path only while rollback remains realistic and tested.

Implementation rules:

- Prefer native .NET configuration and options for the first simple flag.
- Read flags at application/API/web edges. Pass ordinary values into deeper services when needed.
- Do not add a shared flag service, registry, factory, cache, or wrapper for a single caller.
- Do not use `Microsoft.FeatureManagement` unless the PR needs its built-in gates, filters,
  per-request snapshots, or Azure App Configuration integration now.
- Do not use an external flag service until multiple deployed services need coordinated dynamic
  changes, auditing, or non-developer operations.
- If a library or service is justified, document why native configuration is insufficient and add
  tests proving enabled and disabled behavior through normal configuration providers.

## Aspire deployment and publish mapping

Aspire deployment/publish output should preserve the same boundaries as this document: production
runtime settings are operator-facing application settings, resource references are generated from the
AppHost model, and local AppHost values stay local unless they are explicitly promoted.

| Source | Aspire/deployment mapping | Documentation location |
| --- | --- | --- |
| Production runtime option section | App setting or environment variable on the consuming deployed service | Production runtime configuration table above |
| Secret value | Secret parameter or managed secret store reference | Secret boundary docs; never example secret values |
| Connection string | Resource reference generated from `.WithReference(...)` or deployment secret/reference | Owning resource/deployment docs, not production option table |
| Endpoint/service discovery value | Resource endpoint reference generated from `.WithReference(...)` | AppHost/deployment docs |
| Existing Azure resource name | Aspire parameter used by `AsExisting(...)` or equivalent deployment customization | Deployment docs for the environment |
| Local AppHost setting | `launchSettings.json`, `ASPIRE_*`, or local environment variable | AppHost/local orchestration section |
| Library/SharedKernel option | Bound by the consuming app only if promoted to production | Library section, then production table when promoted |

Deployment rules:

- keep `src/ViajantesTurismo.AppHost` as the deployment model source for resources and references
- pass resource relationships with `.WithReference(...)` instead of copying connection strings or URLs
- use Aspire parameters for deployment-time choices such as existing Azure resource names
- document production app settings in this file before adding deployment environment variables
- document secrets by source and owning boundary; do not put secret values in docs, AppHost code, or
  source-controlled settings files
- customize generated deployment resources with publish/deployment APIs only when the setting belongs
  to infrastructure shape, not application behavior

### Option grouping and variable groups

Do not create a generic “variable group” for all library or SharedKernel options. Group settings by
the configuration section that owns the behavior and by the deployed service that consumes it.

Recommended grouping:

| Grouping level | Use for | Example |
| --- | --- | --- |
| Options section | Related application behavior | `Security:RateLimiting:*` |
| Deployed service | Environment variables applied to one runtime service | Catalog API service app settings |
| Deployment parameter set | Infrastructure choices required by publish/provisioning | Existing ACA environment name/resource group |
| Secret boundary | Credentials and secret references | Database connection secret/reference |

CI/CD platforms may still use their own “variable group” feature, but that is deployment plumbing.
The repository standard remains the options section and production table. If a CI/CD variable group
is used, mirror the section names and service ownership from this document instead of inventing a
separate taxonomy.

### Ensuring every option is configured correctly

Every production-bound option must have:

1. one owning options type and section name
2. a row in the production runtime configuration table
3. a default or documented requirement to supply a value
4. startup validation with `IValidateOptions<TOptions>` or source-generated validation
5. `ValidateOnStart` in the consuming production service registration
6. a test proving the section binds through normal configuration or deployment-equivalent overrides
7. a documented environment variable name using `__`

Library options that are not production-bound need only library-level defaults and validation. Promote
them to the production table when a deployed app binds them from configuration.

## Library and SharedKernel options

Library options are consumed by application code but are not automatically production settings. They
become production settings only when an app binds them from app configuration and documents them in
the production table above.

| Area | Option/value | Classification | Decision |
| --- | --- | --- | --- |
| SharedKernel PostgreSQL event sourcing | Schema name | Provider option | Keep provider-level option and identifier validation; add app binding only when a deployed app needs environment-specific schema selection. |
| Standard HTTP resilience defaults | Resilience policy | Library policy | Defer to a resilience policy review; do not replace framework defaults speculatively. |

Library option rules:

- expose `Add{Feature}` registration methods with clear option ownership
- keep defaults close to the options type or registration site
- prefer `BindConfiguration(sectionName)` when the app owns the section path
- use `Action<TOptions>` overloads for tests or library consumers that need direct overrides
- do not place library-only options in the production table until a production app binds them

## AppHost and local orchestration configuration

AppHost values describe local Aspire orchestration and developer resources. They are not production
runtime settings unless deployment docs explicitly promote them.

| Value | Classification | Decision |
| --- | --- | --- |
| Resource names such as `cache`, `database`, and `catalog-api` | Aspire/service-discovery identity | Use `ResourceNames`; do not inline strings in AppHost orchestration code. |
| Public Web sitemap canonical origin | Local AppHost endpoint reference | AppHost injects `PublicWeb__Sitemap__CanonicalOrigin` from the Public Web HTTPS endpoint so local crawler URLs match the active Aspire endpoint. |
| Management Web sign-in limit | Local AppHost configuration | When `AppHost:ManagementWeb:SignInPermitsPerMinute` is set, AppHost passes it to Management Web as `Security__RateLimiting__SignIn__PermitsPerMinute`. The hosted tests set `600` because every browser of a run signs in from one machine. Unset, Management Web keeps its default. |
| Disposition history signing key | Local AppHost configuration | In run mode AppHost passes `Documents:DispositionHistory:Signing:KeyId` and `:Key` from its own configuration to the Admin API. When they are not set it generates a key for that run, so an export from one run does not replay in the next. |
| Local web analytics | Local opt-in tooling | `Aspire:Features:WebAnalytics=true` adds a self-hosted Umami with a PostgreSQL server of its own to a `Full` profile run and gives Public Web `ConnectionStrings__umami`. The containers have the session lifetime and no volume. |
| Container image SHA-256 values | Local orchestration supply-chain pins | Keep as AppHost constants; not runtime configuration. |
| AppHost performance smoke variables | Local opt-in tooling | Keep as environment variables for the local performance harness. |
| Launch profile localhost ports | Developer tooling | Keep in `launchSettings.json`; not production runtime configuration. |

AppHost rules:

- model resources and dependencies in AppHost code
- use `.WithReference(...)` for connection strings and service-discovery injection
- keep resource names centralized in `src/ViajantesTurismo.Resources/ResourceNames.cs`
- document local-only opt-in variables near the AppHost or owning feature docs

## Test and tooling configuration

Test/tooling settings configure validation, analyzers, generators, benchmarks, fixtures, and local
harnesses. They must not be documented as production runtime settings.

| Value | Classification | Decision |
| --- | --- | --- |
| Analyzer `.editorconfig` options | Analyzer/tooling value | Keep in analyzer configuration. |
| Test fixture connection strings | Test value | Use in-memory configuration or test host overrides. |
| Benchmark and k6 values | Test/tooling value | Keep in the benchmark or performance-test docs. |
| Source-generator options | Build/tooling value | Keep in analyzer config or project properties. |

Test/tooling rules:

- override options through normal configuration providers or dependency injection
- do not duplicate production wiring solely for tests
- keep secrets and real production values out of test settings
- keep generated and benchmark-specific values out of production inventories

## Research baseline and presentation guidance

This policy follows official Microsoft and Aspire guidance:

- <https://learn.microsoft.com/aspnet/core/fundamentals/configuration/>
- <https://learn.microsoft.com/azure/azure-app-configuration/concept-feature-management>
- <https://learn.microsoft.com/dotnet/core/extensions/configuration>
- <https://learn.microsoft.com/dotnet/core/extensions/configuration-providers>
- <https://learn.microsoft.com/dotnet/core/extensions/options>
- <https://learn.microsoft.com/dotnet/core/extensions/options-library-authors>
- <https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator>
- <https://learn.microsoft.com/dotnet/architecture/cloud-native/feature-flags>
- <https://learn.microsoft.com/dotnet/aspire/fundamentals/app-host-overview>
- <https://learn.microsoft.com/dotnet/aspire/app-host/configuration>
- <https://learn.microsoft.com/dotnet/aspire/deployment/azure/aca-deployment>
- <https://martinfowler.com/articles/feature-toggles.html>

Documentation structure follows these practices:

- put the operator-facing production table first
- separate app configuration from host, AppHost, library, and test/tooling configuration
- show both hierarchical keys and environment variable names
- include defaults, units, validation range, and logging safety in one scan-friendly table
- explain where non-production values live instead of mixing them with operator settings
- document secrets by storage boundary, not by example secret values
- map deployable settings from the production table to service app settings or Aspire deployment
  parameters

## Classification policy

Use the smallest durable mechanism for each value:

| Kind | Use when | Example |
| --- | --- | --- |
| Production configuration | Operators may change the value per environment | timeouts, retention windows, feature flags |
| Secret | Value grants access or identifies a credential | connection strings, API keys |
| Library option | A reusable package or SharedKernel component exposes behavior to app consumers | provider schema option |
| AppHost value | Aspire local orchestration needs a stable resource or tool value | `ResourceNames.Cache` |
| Constant | Value is a protocol, route, or internal invariant | health endpoint path |
| Domain invariant | Business rule protected by domain code | booking status transitions |
| Test/tooling value | Local-only harness or developer workflow value | smoke-test arguments |

Do not move constants into configuration just because they are strings. Do move production values
when environments need different values or operators need documented control.

## Hardcoded value policy

Review hardcoded values in production code before adding a new configuration surface.

Move a value to production configuration when:

- operators may tune it per environment
- the value affects reliability, availability, throughput, cost, or compliance
- the value is a timeout, lock duration, lease, retry/backoff, polling interval, batch size,
  cache duration, queue size, concurrency limit, threshold, feature switch, or deployment endpoint
- changing the value should not require rebuilding the application

Keep a value as code when:

- it is a domain invariant or public contract limit
- it is a route template, health endpoint path, telemetry semantic name, resource name, or protocol value
- it is test, analyzer, source-generator, benchmark, or local tooling configuration
- the value has no current operational owner or environment-specific need

Prefer named constants for code-owned values that appear in more than one place. Do not add a new
options type for a single caller unless the setting needs validation, operator documentation, or
future environment override now.

## Naming, binding, and validation

- Use PascalCase section names matching the owning feature or component.
- Use descriptive key names with units in the name when the type is not self-evident.
- Use .NET `TimeSpan` options for durations and document values in round-trip `c` format.
- Bind each options type from one named section.
- Use `IValidateOptions<TOptions>` for runtime validation instead of inline validation lambdas.
- Use `ValidateOnStart` for production services where invalid configuration should fail fast.
- Use `IOptions<TOptions>` for static startup configuration.
- Use `IOptionsMonitor<TOptions>` only when the service must observe changes after startup.
- Avoid `IOptionsSnapshot<TOptions>` in singleton services.

Validation failures should include the section/key or setting purpose. Safe range validation should
reject disabled-looking values such as zero or negative durations unless zero is explicitly supported
and documented.

## Analyzer and static-check direction

Analyzer coverage should be conservative:

- flag production `src/` values that look like tunable operational policy
- exclude migrations, generated code, source generators, analyzers, tests, benchmarks, and AppHost
  local-tooling glue by default
- prefer warnings with fix guidance over auto-fixes for ambiguous values
- never flag domain invariants, contract constants, route templates, telemetry names, or resource names
  without a precise rule
- document intentional exceptions near the value or in this file

## Current classification notes

| Value | Classification | Action |
| --- | --- | --- |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Production configuration | Already documented in OpenTelemetry guidance. |
| Catalog projection batch size | Configuration candidate | Defer until projection runtime ownership and operational tuning needs are clear. |
| `AllowedHosts` | Production configuration | Required outside Development on every HTTP service; documented in the production table above. |
| CDN asset URLs | External asset policy | Decide asset strategy before configuring broadly. |
| Endpoint paths, route templates, and contract limits | Constant or domain/API invariant | Keep centralized constants and validation rules unless the public contract changes. |
| Feature flags | No active production flags | Add only with a current feature that needs controlled rollout, then document owner and expiry. |
