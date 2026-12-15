# Error handling and OWASP alignment

## Purpose and scope

This page defines how ViajantesTurismo reports failures to users, what it records about them, and how new or unknown errors are triaged. It also records
where the repository stands against the relevant OWASP guidance, so gaps are visible and tracked instead of assumed.

It follows these OWASP sources:

- [Error Handling Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Error_Handling_Cheat_Sheet.html)
- [Logging Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html)
- [OWASP Top 10:2025 A09 Security Logging and Alerting Failures](https://owasp.org/Top10/2025/A09_2025-Security_Logging_and_Alerting_Failures/)
- [OWASP Top 10:2025 A10 Mishandling of Exceptional Conditions](https://owasp.org/Top10/2025/A10_2025-Mishandling_of_Exceptional_Conditions/)

A full ASVS mapping is intentionally not included. Only requirement 16.5.1 of ASVS 5.0 (a generic message for unexpected
or security-sensitive errors, with no stack traces, queries, keys or tokens) was checked against the ASVS text. Add other
requirements only after each is checked the same way.

Related pages: the [security baseline](security-baseline.md), the [threat model](threat-model.md), [OpenTelemetry custom telemetry](../OPEN_TELEMETRY.md),
[API I/O and streaming contracts](../API_IO_AND_STREAMING.md), and [production readiness](../operations/production-readiness.md).

## User-facing error rule

The rule is tiered. Pick the tier by what the caller knows about the failure.

### Tier 1: validation errors with a known field

- Field-keyed validation errors go to the `EditContext` through `ValidationMessageStore`, applied by the SharedKernel
  `ServerValidationBinder` with a list of known fields and a length cap per message.
- The form shows an `ErrorSummary` that links to each invalid field and receives focus when it appears, following the
  [GOV.UK error summary pattern](https://design-system.service.gov.uk/components/error-summary/).
- Messages are authored by our own validators, have a bounded length, and never echo user input or file names.

### Tier 2: everything else

- Any failure without a known field, and every non-validation failure, shows fixed copy chosen by the caller
  (`HttpOutcomeMessages` from SharedKernel, with the copy strings from `UserFacingErrorMessage`).
- Unhandled faults in a page are caught by the `RecoveryErrorBoundary` in the layout and logged through
  `IUiFailureReporter`, which records the exception type and trace id only.
- Server validation text is never joined into a free-form message.
- The RFC 9457 `detail` member exists so the client can help the user correct the problem. Clients must not parse it.
- Users never see a stack trace, exception text, or implementation details.

### Unexpected errors

- Unexpected errors are logged server-side with the exception type only, plus the trace id. Exception messages and stack traces are not logged
  as free text because they can carry personal data.
- The user sees the trace id so support can find the matching trace and log entries.

### What domain errors may echo

Domain errors, such as those in `src/ViajantesTurismo.Admin.Domain/Tours/BookingErrors.cs`, may interpolate domain enum
member names, integers and limits that the domain computed or validated. They must not interpolate caller-supplied free
text, file names, request identifiers or exception messages. The contract enums travel as numbers, so an unknown string
fails in deserialization with a message that does not contain it, and an out-of-range number echoes only as an integer.
A listing of the valid values helps the client correct the request, as RFC 9457 intends for `detail`. A new domain
error that interpolates a string the caller controls breaks this rule. If enum values are later accepted as strings,
an unknown string must still fail in deserialization or be validated before it reaches an error.

## Mapping to OWASP recommendations

Status from a read-only review of the code; runtime behavior is not exercised. Evidence lists repository paths only.

| OWASP recommendation | Status | Evidence |
| --- | --- | --- |
| Do not log sensitive data; sanitize log content | Implemented | `src/ViajantesTurismo.ServiceDefaults/ViajantesTurismoServiceDefaults.cs` and the SharedKernel service-defaults and observability packages (`IncludeFormattedMessage=false`, `IncludeScopes=false`, `LogRecordPrivacyProcessor`, `ActivityPrivacyProcessor`, `RecordException=false`); `docs/security/security-baseline.md` forbids PII, tokens, and CSV rows in logs |
| Fail closed on telemetry privacy | Implemented | `observability/otel-collector/privacy.yaml` |
| Structured logs with stable identifiers | Implemented | `docs/OPEN_TELEMETRY.md` (stable `EventId` values and names) |
| Rate limiting and input size limits | Implemented | `docs/security/security-baseline.md` (named rate-limit policies, import size caps) |
| Do not send exception text or stack traces to clients | Implemented | No exception text is sent to clients; development exception pages are gated by environment in `src/ViajantesTurismo.Management.Web/Program.cs` and `src/ViajantesTurismo.Public.Web/Program.cs` |
| Global exception handler on every service | Partial | The Admin and Catalog API hosts (the Catalog API also hosts Branding) register `AddUnhandledExceptionHandler` and `UseExceptionHandler` in their `Program.cs`; Management.Web and Public.Web keep `/Error` pages |
| Consistent 4xx/5xx mapping and monitoring | Partial | Local Grafana tracks the HTTP 5xx ratio and the `sharedkernel_aspnetcore_unhandled_exceptions_total` counter from the API hosts. Production routing is pending. |
| Validation text authored by us, no echo of input | Implemented | Domain errors echo only domain enum names, integers and limits, never caller-supplied text; see [What domain errors may echo](#what-domain-errors-may-echo). The documentation 404 uses a fixed detail |
| Log security events (authentication, authorization, rate limit, validation failures) | Partial | The Admin and Catalog API hosts call `AddAuthenticationEventTelemetry` and `AddRateLimitEventTelemetry` (JWT bearer failure, challenge, forbidden, rate-limit rejection; `EventId` 4501 and 4404); validation failures are not logged as security events |
| Handle UI-level errors without losing the session | Implemented | `src/ViajantesTurismo.Management.Web/Components/Layout/MainLayout.razor` wraps page content in the SharedKernel `RecoveryErrorBoundary`, which shows fixed recovery copy, resets on navigation and logs through `IUiFailureReporter`; `blazor-error-ui` remains as the last resort. Handled failures are logged and counted in `sharedkernel_blazor_handled_failures_total` (meter `SharedKernel.Blazor`, attributes `error.type` and `sharedkernel.blazor.operation`) |
| Incident response process | Partial | Notes only in `docs/operations/production-readiness.md`; `SECURITY.md` covers vulnerability reporting only |
| Protect logs from tampering and unauthorized access | Partial | The observability stack under `observability/` is local-only |
| Alert on errors and suspicious activity | Partial | Grafana has local alerts for unhandled exceptions and the HTTP 5xx ratio. The HTTP platform dashboard also shows authentication and rate-limit counts. Production routing is pending. |
| Summarize repeated errors | Missing | No aggregation of repeated errors |
| Never swallow exceptions silently | Partial | The malware-scanner catch in `src/ViajantesTurismo.Admin.Api/Customers/Import/CustomerImportEndpoints.cs` now logs `EventId` 1 `CustomerImportScannerFailed` with the failure type and still fails closed; the Management.Web pages that catch `Exception` report through `IUiFailureReporter` (`EventId` 7001, exception type and trace id only) and still show fixed copy |
| Honeytokens | Missing | Not expected now |

## Triage flow for new and unknown errors

Triage uses regular telemetry only. There is no separate error-tracking system.

1. Unhandled failures are logged with `EventId` 4001 and counted in
   `sharedkernel_aspnetcore_unhandled_exceptions_total` tagged `error.type`, `http.route`,
   and `sharedkernel.aspnetcore.handled`.
   Handled failures that would otherwise be swallowed are logged with their own stable `EventId`.
2. Check the unhandled-exceptions alert for observations in its query window and the HTTP 5xx ratio alert for elevated server errors.
3. The responder opens the trace id in the logs and traces backend and classifies the error as known or new.
4. The fix starts with a failing test, as required by the repository `AGENTS.md`. Then add or adjust fixed copy or a mapped error.
5. Close the alert, or silence it with a recorded reason.

Current state:

- Adopted in the Admin and Catalog API hosts: the SharedKernel exception handler (`AddUnhandledExceptionHandler`), which answers 500 with an RFC 9457
  `application/problem+json` body holding only `status`, `title`, `type`, and `traceId`; and `AddAuthenticationEventTelemetry` and
  `AddRateLimitEventTelemetry` for authentication and rate-limit events and rate-limit rejections. `ServiceDefaults` exports the
  `SharedKernel.AspNetCore`, `SharedKernel.AspNetCore.Authentication` and `SharedKernel.AspNetCore.RateLimiting`
  meters. The Collector translates their unhandled exception, authentication event, and rate-limit counters for
  Prometheus.
- The handler covers only exceptions that no endpoint maps. Endpoints write their own RFC 9457 bodies and error documentation links.
- Not adopted: Management.Web and Public.Web render an error page through `UseExceptionHandler("/Error")`, so they do not register the handler.
  Reporting from those hosts is tracked separately.
- Exists today: structured logs with stable `EventId` values, the privacy processors, trace ids, and the local Prometheus, Loki, Tempo, and Grafana stack.
- Open decisions, not yet made: the production telemetry sink, alert rules, alert routing, alert thresholds (including the 5xx ratio), and the owner of triage.
  This page does not set values for them. They belong in the deployment runbook referenced from `docs/operations/production-readiness.md`.

## Reuse

The reusable parts now come from SharedKernel:

- `SharedKernel.AspNetCore`: the unhandled-exception handler with its bounded error counter.
- `SharedKernel.AspNetCore.Authentication` and `SharedKernel.AspNetCore.RateLimiting`: logging and counting of
  authentication, authorization and rate-limit security events.
- `SharedKernel.HttpClients` and `SharedKernel.Blazor`: `HttpOutcome` messages and the validation-to-`EditContext` helper.
- `SharedKernel.Blazor`: privacy-safe reporting of handled UI failures, the logging error boundary, and the accessible
  upload status component.

Library changes belong in SharedKernel and need application compatibility validation before adoption, as described in `docs/sharedkernel/development.md`.
