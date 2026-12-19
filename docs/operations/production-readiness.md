# Production readiness and operations

This runbook defines the current minimum production-readiness baseline for the Aspire-hosted
application. It is intentionally platform-neutral until a target hosting platform is selected.

## Management operations overview

Administrators use **Operations** in Management Web to see read-only scheduling and delivery
summaries. The banner shows the Management Web environment. The Admin summary endpoints return
aggregate metadata with `Cache-Control: no-store`.

| Card | Evidence |
| --- | --- |
| Scheduled jobs | Document maintenance schedules registered in PostgreSQL. The maintenance link opens execution timelines and counts-only batch evidence. |
| Running jobs | Document maintenance schedules with an active lease. Oldest age starts at execution start. |
| Failed jobs | Document maintenance schedules whose latest execution failed. Oldest age starts at failure completion. |
| Catalog delivery retries | Catalog rows with a persisted future or due consume retry in Admin's delivery transport. Oldest age starts at transport receipt. The due count includes leased retries whose retry time is at or before the snapshot. |
| Catalog terminal failures | Terminal rows for Catalog in that transport. Oldest age starts at the transition to terminal failure. |
| Pending outbox | Unpublished Admin outbox messages, including scheduled retries. Oldest age starts at enqueue time. |
| Idempotency duplicates | Catalog retains completed duplicate counts and the latest observation per event. |
| Stuck sagas | Pending Gallery placements with a due retry after repeated wake attempts, with the oldest due age. The Gallery link opens the read-only placement viewer, which links to the workflow trace. |

A measured zero has its own empty state. Counts missing their data source or affected by a
failed request are shown as unavailable. **Refresh** reads fresh maintenance and messaging snapshots.
The Catalog retry and terminal failure cards link to the same bounded, read-only delivery view
for that consumer.

The dashboard reads optional non-negative limits from Management Web's
`Operations:Dashboard:MaximumCounts` configuration. The keys are `scheduled-jobs`, `running-jobs`,
`failed-jobs`, `pending-outbox`, `catalog-retry-backlog`, `catalog-terminal-failures`,
`idempotency-duplicates`, and `stuck-sagas`. The scheduled-jobs limit applies to the due count.
The other limits apply to each card's displayed count. A measurement at or below its limit is
within threshold. Missing measurements and unconfigured limits have separate statuses.
Record each deployment's values and alert delivery in its runbook.

**Inspect pending outbox** lists unpublished Admin outbox messages and their publishing attempts.
Filter by exact event ID, event type, and enqueue date in UTC. The Pending outbox card shows
the oldest pending age across the queue. The details page returns up to 25 rows at a time.
It exposes event identifiers and attempt metadata. Message bodies stay hidden unless an Admin
loads one through a confirmed control. Stored errors and claim information stay in storage.

On **Catalog deliveries**, choose **Inspect completed duplicates** to see retained Catalog inbox
totals and each event's duplicate count and latest observation in UTC. Search by exact event ID,
an inclusive **Observed since (UTC)** time, or both. Results show up to 25 events at a time.

### Messaging triage controls

Both delivery pages also filter by an exact **Workflow ID**, the workflow correlation identifier
that SharedKernel records with the envelope. Each row shows that identifier when one was recorded.
**Catalog deliveries** also filters by consumer. The Admin database transport hosts only the
`catalog` consumer. The API rejects any other value instead of returning an empty page. The
retained published outbox lookup also takes a workflow ID and returns the row only when its
recorded workflow matches.

Each row offers **Load body** and **Export metadata**. Terminal Catalog deliveries also offer
**Requeue**. Only the `Admin` role holds `operations.messaging.control`, so a single Admin can run
every control. Each control needs a confirmation, a reason of up to 500 characters and a request ID.
Controls use the mutation rate limit, and their responses aren't cached.

- **Load body** shows the stored payload, content type and encoding for an outbox message or an
  unfinished Catalog delivery. The body stays hidden until you confirm. It appears only in that
  panel and is never part of an export. A body longer than 8,388,608 characters, as the database
  counts them, returns a conflict and isn't transferred.
- **Requeue** returns one terminal Catalog delivery to ordinary delivery with a fresh attempt
  budget. It uses the SharedKernel `IntegrationEventTransportPoison.ReleasePoisoned` operation. The
  API returns a conflict for a delivery that isn't terminal and not found for a processed delivery.
  One failure is requeued once. Of two requeues at the same time, the other returns a conflict with the
  problem code `concurrency_conflict`.
- **Export metadata** downloads a JSON file for one event. It contains the retained outbox row and
  the unfinished Catalog delivery rows. It excludes bodies, stored errors and claim owners.

The `operations.messaging_control_audit` table records each accepted control. Each record holds
the request ID, action, event ID, actor subject, reason and time. A requeue also holds the time of the
failure it released. The record never holds the body or the stored error. Resending the same request
returns the same result without a second audit record. A request ID reused for a different control is
rejected.

Body reads use the SharedKernel `IntegrationEventPayloadReader`. The database compares the stored
length with that bound, so an oversized body isn't read. Message resend and purge aren't offered,
following the default decisions below. No control receives or deletes a message.

Default decisions for this triage scope:

| Decision | Default |
| --- | --- |
| Message bodies | Loaded on demand by an Admin, with an audit record |
| Requeue, export, resend and purge | Admin-only, confirmed and audited; resend and purge aren't offered |
| Retention | Unchanged for outbox, transport and inbox rows. The control audit has no purge job, like the maintenance control audit |
| Filters | Exact event ID, workflow ID, consumer and event type, plus the existing time bound |

### Gallery workflow operations

The Gallery placement is the only saga in the application. Each placement uses its intent ID as
its workflow ID. Catalog records that ID on the original wake, on a bootstrap wake that resumes
the placement, and in its outbox. **Workflow trace** in Operations combines these metadata-only
sources for one workflow ID:

- The Gallery placement: correlation ID, Catalog tour and sequence, current state, last committed
  event, next scheduled wake retry and updated age.
- Pending Gallery wakes that carry the workflow ID.
- Admin outbox and Catalog delivery rows that carry the workflow ID.
- A timeline of their retained times, with no payload or stored error text.

The trace lists stuck candidates for review and never repairs them. A candidate is one of these
signals:

- A repeated wake retry is due: a pending placement has a wake with at least
  `MinimumRepeatedWakeFailures` (2) failed publications whose next attempt is at or before the
  read time. This is the same rule as the retry health card.
- A missed wake: the placement is pending, its original wake was published, and no wake remains
  queued.
- An Admin outbox row for the workflow is retrying after a failed publication.
- A Catalog delivery for the workflow reached terminal failure. Catalog poisons a delivery after
  10 failed consume attempts.

These are today's thresholds, kept unchanged. No time-based stalled-transition threshold exists. A
pending placement without another signal shows only its updated age. Wake and outbox retry times
come from the SharedKernel outbox relay defaults, which the application leaves unchanged.

Only `Admin` holds the Catalog `operations.read` permission, so the viewer, the trace and the
diagnostics download work for a single Admin. They are read-only. The Catalog API records each
placement lookup, workflow trace and diagnostics download in `operations.gallery_access_audit`.
Each record holds the action, actor subject, tour and sequence or workflow ID, whether metadata was
found, and the time. It holds no payload, stored error or personal data. The diagnostics download
uses its own Catalog route, so the audit tells a download apart from a view. The export contains the
allowlisted placement, wake and timeline metadata and never includes payloads, stored errors or
secrets. No privileged payload export exists. Protected rollout
qualification of these routes is deployment work and is out of scope here.

Default decisions for this workflow scope:

| Decision | Default |
| --- | --- |
| Saga viewer, workflow trace and diagnostics export | Admin-only, read-only and audited |
| Stalled-transition and timeout thresholds | Unchanged and documented above |
| Protected rollout qualification | Out of scope; deployment work |

## Document maintenance history

Administrators and users with `OperationsScheduleController` can open document maintenance. The
history shows the last 20 recorded batches for each retention job. Each row shows its UTC timestamp,
outcome, removed count, and hold count. The Admin response uses no-store caching.

Each job shows the current schedule state, next recurring due time, active execution, and paged
execution history. A separate batch timeline shows the retention work completed during executions.
The job view identifies unregistered schedules, paused schedules, and recurring work due for a
worker. An execution whose lease expired can have an unrecorded outcome.

An Admin can confirm pause, resume, queue, and retry actions. Users with
`OperationsScheduleController` retain that capability. The audit records the actor, action, target,
and reason. A queued manual run or retry waits while the schedule is paused. An active execution can
finish. Resending the same request changes nothing more. When two copies of one request arrive at the
same time, the second returns a conflict with the problem code `concurrency_conflict`.

### Document maintenance scheduler rollout

The Admin API starts the PostgreSQL scheduler for its three retention jobs. The scheduler advances
the one-day delay from scheduled completion on the database clock. Manual runs and retries leave
that cadence intact.

1. The Admin migrations create the scheduler tables. The runtime requires the migrated schema.
2. Stop every Admin instance from the previous polling release before starting the scheduler
   release. Those instances run their retention jobs outside lease coordination.
3. Check that the three jobs have registered and that their runs and next due times appear in the
   database-backed scheduling data. Verify that the authenticated Admin can see the controls.
   The API requires `operations.schedule.control` for each confirmed action.

During an interruption, an unfinished execution can be recovered under the same run ID after its
lease expires. Completed purge batches and their recorded evidence remain committed. If the
deployment must return to the previous release, stop the scheduler and let in-flight work settle
before starting that release. Preserve the scheduler and control audit records.

## Deployment and promotion model

Use the AppHost model as the source of truth for service relationships, dependency order, and
health probes. Use the release workflow as the source of truth for version calculation and artifact
publication.

Promotion order:

1. Build and test the commit that will be released.
2. Calculate the release version with the existing release tooling.
3. Publish immutable application artifacts and container images for that version.
4. Deploy the same artifact version to each environment; do not rebuild between environments.
5. Run the migration bundle or the reviewed script of each context, then `DatabaseInitializer`, then the API and web
   services.
6. Run smoke checks against the deployed endpoints before promoting to the next environment.

Target environment assumptions:

- The first production deployment target is not selected yet.
- Each environment owns its secrets, connection strings, DNS names, and platform resource names.
- Application artifacts are immutable between environments.
- `aspire publish` writes a Linux x64 migration bundle and an idempotent SQL script for each context.
  Release prep builds both and keeps the scripts for review. No application applies migrations. See the
  [database initializer guide](../../src/ViajantesTurismo.DatabaseInitializer/README.md#apply-migrations-in-a-deployment).
- Public Web and Management Web are externally reachable; backend APIs should be private unless the
  selected platform requires a controlled ingress path for smoke checks.

Configuration boundaries:

- Secrets and connection strings belong in the deployment platform or managed secret store.
- Runtime options documented in [Configuration Standards](../CONFIGURATION.md) may be promoted as app settings or environment variables.
- Local AppHost values stay local unless operators explicitly need an environment-specific setting.
- Image tags and digests for infrastructure resources stay pinned independently from application versions.

## Health and readiness strategy

Every ASP.NET Core service that calls `MapHealthEndpoints()` exposes:

| Endpoint | Scope | Expected use | Public detail |
| --- | --- | --- | --- |
| `/alive` | liveness-only checks tagged `live` | restart unhealthy process | status text only |
| `/health` | full health/readiness checks | deployment gate, load-balancer readiness, smoke checks | status text only |

Production policy:

- Keep health payloads terse; do not expose exception details, connection strings, dependency names with secrets, or stack traces.
- Add dependency checks only when the service cannot safely accept traffic without that dependency.
- Use `/alive` for process restarts; use `/health` for readiness and promotion gates.
- Keep backend APIs internal in production where the hosting platform supports private service networking.
- Treat a failing `/health` after deployment as a failed promotion until triaged.

## Planned maintenance

Set `Maintenance__Enabled=true` on the HTTP services in the maintenance window, then restart or
redeploy those services with the updated configuration. The switch defaults to `false`, and an
invalid Boolean prevents the affected host from starting. Restore `false` and restart or redeploy
to reopen a service after the work is complete.

| Surface | Maintenance response |
| --- | --- |
| Admin API and Catalog API | Eligible requests receive `503` Problem Details with `Cache-Control: no-store`. API authorization still applies to protected routes. |
| Management Web and Public Web | HTTPS requests receive a standalone `503` page with `Cache-Control: no-store`. The page works without sign-in, downstream HTTP calls, or assets. |
| `/health` | `503 Unhealthy` with the usual status-only body. Probe a service instance directly when ingress has removed it from rotation. |
| `/alive` | Continues to report process liveness. Use this endpoint for restart probes so planned maintenance does not trigger recovery loops. |
| Database initializer and background workers | Continue their configured workload. Drain or stop workers separately if the procedure requires quiescent databases or queues. |

Readiness failure may cause ingress to return its own `503`. Verify the actual external response
alongside direct health probes before the window when a maintenance page must reach visitors.
[ASP.NET Core health checks](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks).

To rehearse locally, run `Maintenance__Enabled=true dotnet tool run aspire run`. The local AppHost
propagates the switch to all four HTTP services and lets the web processes start once their API
processes start. Database and migration ordering still applies. Restart without the switch and
verify `/health` and the ordinary browser or API responses before ending the rehearsal.

## Smoke-test strategy

Run smoke checks after deployment and before promotion. Checks must be read-only unless a future
runbook explicitly marks a test account and cleanup path as production-safe.

Minimum scope:

| Surface | Check | Expected result |
| --- | --- | --- |
| Public Web | `GET /` and `GET /health` | page returns success; health is `200 Healthy` |
| Management Web | `GET /health` and auth shell route | health is `200 Healthy`; protected UI does not allow anonymous data access |
| Admin API | `GET /health` through internal or management network | `200 Healthy` |
| Catalog API | `GET /health` through internal or management network | `200 Healthy` |
| Worker dependencies | API health after migration and worker start | no readiness failure caused by database or transport setup |

Manual smoke path:

1. Confirm deployed artifact version matches the release version.
2. Call `/alive` on each reachable service.
3. Call `/health` on each reachable service.
4. Open the public web home page.
5. Open the management web entry point and verify authentication is required before protected data is shown.
6. Review structured logs for startup errors, migration failures, and repeated dependency retries.

CI and release path:

- Keep smoke checks read-only by default.
- Run the same checks against local Aspire before release when practical.
- Run deployed-environment smoke checks after migration completion and before traffic promotion.
- Use internal networking or a temporary restricted runner path for backend API health checks.
- Do not add production data mutations until a test account, cleanup rule, and audit trail exist.

Worker dependency validation is indirect today: verify migration completion, API readiness, and worker
startup logs. Add a direct worker smoke probe only after a production-safe queue or message transport
check is defined.

## Backup, restore, and disaster recovery

Persistent inventory:

| Resource | Current source | Backup scope |
| --- | --- | --- |
| Admin database | AppHost PostgreSQL `admin-database` | schema, data, migration history |
| Catalog database | AppHost PostgreSQL `catalog-database` | schema, data, migration history |
| Management security database | AppHost PostgreSQL `security-database` | `security` schema, protected tickets and token records, key ring, migration history |
| Management key-encryption certificate | Deployment secret store | PKCS#12 and its password under separate access controls |
| Redis cache | AppHost Redis `cache` | no durable backup; it holds cached data and shared rate-limit counters, not sessions |
| Media assets | Catalog/media application paths | original files, variants, metadata, malware-scan state |
| Release artifacts | release workflow output | immutable images, tags, digests, SBOM/provenance when available |

Minimum backup expectations until platform selection:

- Provision the Admin PostgreSQL database with `LC_CTYPE` set to `C.UTF-8`, `C.utf8`,
  `en_US.UTF-8`, or `en_US.utf8`. The initial migration rejects other locales because Customer email
  uniqueness uses `citext`, whose case folding is fixed when the database is created.
- Back up PostgreSQL before destructive migrations and before production promotion.
- Retain enough restore points to return to the previous known-good release window.
- Store backups outside the application runtime environment.
- Treat media assets as durable business data; back up metadata and object bytes together.
- Test restore into a non-production environment before trusting a backup policy.

Restore validation:

1. Restore database and media into an isolated environment.
2. Run migration status checks without applying unapproved forward migrations.
3. Keep document maintenance paused and replay the document disposition history recorded after the
   backup point. See [restore suppression](document-retention-and-legal-hold.md#restore-suppression).
4. Start APIs and web frontends against the restored data.
5. Run the smoke-test strategy.
6. Record restore duration, restored artifact IDs, backup timestamp, replay report and validation result.

Treat the Management security database and its key-encryption certificate as a recovery set. Restoring
the database alone cannot recover sessions protected by a missing certificate. Keep the matching
certificate under the deployment secret store's version and access controls. Use an isolated
environment and synthetic users to test that a fresh Management instance can read the restored key
ring and protected state. Before reconnecting a restored production store, explicitly decide whether
to invalidate restored sessions. Tokens revoked or rotated after the restore point cannot be assumed
usable. Record the exercise outcome without recording any ticket, token, certificate, or password.

Follow-up implementation issues are required after the hosting platform and recovery objectives are
chosen. No hard RPO, RTO, frequency, retention period, or backup product is encoded here because those
are product and operations decisions.

The [document retention and legal-hold policy](document-retention-and-legal-hold.md) sets the
retention periods for generated artifacts and audit records. Its restore suppression section describes
the append-only disposition history, its completeness watermark and the replay after a restore.
Backup and WAL expiry, encryption and recovery access, copy owners, the authoritative history
copy and a protected restore rehearsal remain
[external prerequisites](document-retention-and-legal-hold.md#external-prerequisites).

## Provision one human Admin

1. Provision one named human account in the deployment's trusted identity provider and assign its
   application `Admin` role using the existing role mapping. Follow the
   [OIDC and BFF configuration](../adr/20260711-provider-neutral-oidc-bff-authorization.md) and
   the [configuration reference](../CONFIGURATION.md). The local AppHost realm is for conformance.
2. Sign in to Management with that account. The same subject administers bookings, tours,
   customers, payments, documents, Catalog and Branding. Public Web remains anonymous.
3. In a non-production rehearsal, use that same subject to confirm pause, resume, queue, and retry
   in **Document maintenance**. Verify that each accepted action records its actor, action, target,
   and reason. Keep the deployed-environment smoke checks read-only.

Keep the confidential Management client, service accounts, database runtime and migration
principals, and CI credentials scoped to their own workloads.

With one active Admin in the **Staff** directory, that Admin saves and explicitly approves
the same payment draft, and the record stores the count. With two or more, a different active
Admin must approve or accept an independent review first. The
[payment guide](../payments.md#staff-workflow) describes the confirmation and audit evidence.
Hold release follows the same staffing rule: the sole Admin releases alone with a reason and audit,
and with two or more active Admins a different Admin approves the request. The
[legal-hold policy](document-retention-and-legal-hold.md#legal-hold) describes both modes.

Give each person in the **Staff** directory the role that matches their duties: only an Admin counts toward the two-person
control, and Operators and Readers never do, however many are listed. The directory cannot check the role at the identity
provider, so registering an Admin or changing a member to Admin needs the confirmation that the person holds it there. The
control looks only at the active Admins now. If an Admin who cannot act was registered by mistake, change the role or
deactivate that member and everything pending completes with the sole Admin. An Admin can also bypass the control by
deactivating the other Admin. The deactivation names a reason code and is audited without free text, and the owner accepts
this because the company runs with one Admin.

## Management OIDC security store

Configure the Management runtime with a dedicated credential in
`ConnectionStrings__security-database`. It needs `CONNECT` on the security database and `USAGE` on
the `security` schema. Restrict object privileges to the following operations.

| Object | Runtime privileges |
| --- | --- |
| `security.management_cookie_tickets` | `SELECT`, `INSERT`, `UPDATE`, `DELETE` for protected ticket and token cache records |
| `security.data_protection_keys` | `SELECT`, `INSERT` for reading and extending the key ring |
| Identity sequence for `security.data_protection_keys.Id` | `USAGE` for new key rows |

Use a separate migration identity that owns these objects and performs schema changes. Give the
runtime role no ownership, migration membership, DDL privileges, or access to other application
databases. Review inherited and `PUBLIC` privileges in the target database. Apply the same runtime
configuration to each Management replica and use the deployment secret store for both the OIDC
client secret and the Data Protection certificate password. The
[configuration reference](../CONFIGURATION.md) lists the required application settings.

Verify this grant set in the selected target by starting Management under the runtime identity,
writing and retrieving protected session state, and checking that schema modification is denied.
Record the rollback procedure for the matching database backup and certificate before promotion.

## Branding co-hosting readiness

[ADR-040](../adr/20260724-branding-module-co-hosting-and-state-distribution.md) makes
Catalog.Api the host for the independent Branding module. The production platform, identity
provider, concrete identity names, database role names, and alert thresholds are undecided. Therefore
the co-hosted topology is not yet production-ready.

The selected platform must provide least-privilege capabilities equivalent to:

| Capability | Required access | Explicitly excluded |
| --- | --- | --- |
| Branding runtime writer | Branding current state, full-state revisions, and Branding outbox DML | Admin data, Catalog domain tables, schema DDL |
| Branding migration identity | `branding` schema and its migration history during deployment | Runtime use, Admin data, Catalog domain tables |
| Branding outbox relay | Claim/update `branding.outbox_messages`; insert `ConsumerName = 'admin'` into Catalog-database `messaging.transport_messages` | Branding settings mutation, Catalog domain tables, Admin data |
| Admin integration event worker transport | `SELECT`/`UPDATE` Catalog-database `messaging.transport_messages` claims, retry, poison, and `ProcessedAt` | Branding current/history/outbox, Catalog domain tables, schema DDL |
| Admin integration event worker projection | Branding inbox, projection, epoch/revision watermark, recovery, and replay-audit DML | Unrelated Admin writes, source database reads, schema DDL |
| Admin API | Read the local Admin Branding projection; Branding recovery fence and recovery action audit DML for the Admin recovery action | Catalog/Branding HTTP credentials and source database credentials |
| Admin recovery action | The `Admin` role begins recovery and authorizes the reseed on the Management **Branding recovery** page; the audit records the subject identifier, action and reason | A separate recovery role, a second-person approval, untracked payload editing |
| Source recovery tooling | Audited poison replay and source-epoch rotation, run with the `Admin` authority | Ordinary application runtime access, untracked payload editing |

After the reseed is authorized, the worker can take up to five minutes to deliver it: a fenced reseed that arrived
earlier waits out its deferral, which doubles from one second up to five minutes. Deferrals do not use consume
attempts, so the row is not poisoned while it waits; log event 2103 `MessageHandlingDeferred` records each one.

These capability labels are requirements, not deployed role names. Co-hosting does not justify one
broad database owner credential. Runtime credentials do not apply migrations. Production OIDC clients,
audiences, and role mappings must be provisioned in a provider separate from local/CI Keycloak.

Separate roles and DbContexts mitigate accidental access, but Catalog and Branding still share one
process and all credentials loaded into it. A process compromise or process-wide failure can affect both
modules. Re-extract Branding when credentials must not coexist, independent availability/scaling/deploy
is required, regulatory/tenant or backup/retention isolation differs, or measured contention justifies
the extra process.

Before the first production deployment of the co-hosted topology:

1. confirm the Catalog API remains privately exposed as intended; an anonymous Branding route does not
   by itself require public backend ingress; and
2. record the platform-specific roles, alert thresholds, and operator owners in the deployment runbook.

## Privacy incidents

Follow the [privacy incident response runbook](privacy-incident-response.md). The Admin owns each
incident. With two or more active Admins, a different active Admin acts as second
responder. Record each tabletop drill with the
[drill template](../templates/privacy-incident-tabletop-record.md). The
[records of processing](records-of-processing.md) list the activities, owners and pending processor
and region decisions.

## Common failures

### Migration failure

Signals:

- A migration bundle or `DatabaseInitializer` exits with failure.
- API services do not become ready.
- `/health` stays unhealthy or unavailable.

Actions:

1. Stop promotion.
2. Inspect migration logs first, then database connectivity and applied migration state.
3. Do not start dependent API services against a partially migrated database.
4. Restore the previous database state if the failed migration made destructive changes and a verified backup exists.
5. Redeploy the previous known-good application version if the migration is not required for rollback compatibility.

### Database unavailable

Signals:

- API `/health` fails.
- Worker logs show connection or retry failures.
- Public or management pages fail when data is required.

Actions:

1. Check database platform health and connection-secret validity.
2. Check network rules between services and the database.
3. Keep services deployed but out of rotation until `/health` recovers.
4. If recovery exceeds the incident threshold, start the restore plan for the owning database.

### Cache unavailable

Signals:

- Management Web `/health` fails if cache is required.
- Management Web registers the output cache but caches no page or data today, so no cached Management data is lost.
  Sessions and Data Protection keys stay in the Management security database.
- Public Web and Catalog stay healthy: their shared rate-limit store adds no health check. Visitor quotas fall back to
  each process's own allowance; `sharedkernel.aspnetcore.rate_limit.shared_store.fallbacks` rises and
  `SharedKernel.AspNetCore.RateLimiting/4402` is logged once per outage.
  See [shared visitor quotas](public-visitor-deployment-validation.md#shared-visitor-quotas).

Actions:

1. Check cache platform health and connection-secret validity.
2. Restart only the cache resource if the platform supports safe restart.
3. Restart Management Web after cache recovery if stale connections persist.
   Public Web and Catalog reconnect on their own and log `SharedKernel.AspNetCore.RateLimiting/4403` when shared
   quotas resume.

### API dependency unavailable

Signals:

- Public Web or Management Web `/health` fails.
- Frontend logs show service-discovery or HTTP dependency failures.

Actions:

1. Check the dependent API `/health` directly from the internal network.
2. Check service discovery and configured endpoint references.
3. Restore the dependent API before restarting frontend services.

## Rollback

Rollback target:

- Prefer redeploying the previous known-good immutable application artifact.
- Preserve database state unless the new migration is incompatible with the previous version.
- Use verified backups only for database rollback or restore.

Rollback steps:

1. Stop promotion and mark the new version unhealthy.
2. Remove the new version from traffic.
3. Deploy the previous known-good application version.
4. If required, restore database backup or run an approved corrective migration.
5. Run the smoke-test strategy again.
6. Keep incident notes with release version, commit SHA, artifact IDs, migration state, and operator actions.

Follow-up needed after target platform selection:

- Document exact hosting environment names, traffic-shift commands, and backup tooling.
- Add platform-specific restore validation steps.
- Automate the read-only smoke checks in CI or release orchestration.
- Create implementation issues for agreed RPO, RTO, retention, restore drills, and media backup tooling.
