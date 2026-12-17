# Test helper inventory

Owner: repository maintainers. Scope: helper classes that live outside xUnit test classes (as SKTEST004
requires), plus the shared test-support projects under `tests/`. Update this page when a helper gains
or loses callers, or when a consolidation is accepted or rejected. Entries are curated; caller counts
are the number of C# files under `tests/` that reference the type, checked with `git grep -lw <name> -- 'tests/**/*.cs' | wc -l`.

See [Test guidelines](../TEST_GUIDELINES.md) for how tests use these helpers.

## Contents

- [Classification rules](#classification-rules)
- [Inventory](#inventory)
- [Shared helper choices](#shared-helper-choices)
- [Rejected consolidations](#rejected-consolidations)

## Classification rules

- **Local-only:** one project or one test area uses it, or it encodes area-specific values. It stays
  next to its callers.
- **Project-level reusable:** several test projects in this repository use it. It lives in a
  `*.Testing` support project or a shared `Infrastructure` folder.
- **Shared-library candidate:** it has no application knowledge and more than one repository would
  use it. It belongs in SharedKernel, and the application consumes it through the pinned package.
- A helper moves only when it has two or more real callers or clear framework-level value.

## Inventory

| Helper | Location | Callers | Classification |
| --- | --- | --- | --- |
| `AspireTestApplication` | SharedKernel package | 11 | Shared library (already consumed, not copied) |
| `PostgreSqlPublicSchemaReset` | SharedKernel package | 3 | Shared library (already consumed, not copied) |
| `PostgreSqlTestDatabasePool` | `PandaBear.SharedKernel.Npgsql.Testing` package | wrapped by `AppHostPostgreSqlFixture` | Shared library (already consumed) |
| `FakeTimeProvider` | `tests/ViajantesTurismo.Admin.Testing/Fakes` | 72 | Project-level reusable. Adds `AutoAdvance` and `ReadCount` beyond a plain fixed clock |
| `FakeUnitOfWork`, `FakeCustomerStore`, `FakeTourStore` | `Admin.Testing/Fakes` | 81, 40, 41 | Project-level reusable. They implement Admin application ports |
| `ThrowingUnitOfWork` | `Admin.Testing/Fakes` | 3 | Project-level reusable. Admin port, few callers |
| `FakeBrandingProjectionStore`, `FakeBrandingRecoveryActionStore` | `Admin.Testing/Fakes` | Admin unit and API suites | Project-level reusable. Admin Branding projection ports |
| `InMemorySubjectRequestCaseStore`, `InMemorySubjectRecordStore`, `SubjectRequestTestData` | `Admin.Testing` | Admin unit and API suites | Project-level reusable. Data-subject request ports and synthetic cases |
| `EntityBuilders`, `DtoBuilders`, `BookingTestHelpers` | `Admin.Testing` | 99, 51, 45 | Project-level reusable. Domain-specific sample data |
| `ApiTestExtensions`, `ToursApiHelper`, `BookingsApiHelper`, `CustomersApiHelper` | `Admin.Testing/Integration/Helpers` | defined in `Admin.Testing`; no other C# file under `tests/` references them today | Project-level reusable by design. Admin API surface only |
| `DocumentNoStoreHeaders` | `Admin.Testing` | 10 | Project-level reusable |
| `HostedTestFixture` | `AppHost.Tests/Infrastructure` | 69 | Project-level reusable inside `AppHost.Tests` |
| `AppHostPostgreSqlFixture` and `PostgreSqlTestServerFixtureTestQueries` | `AppHost.Tests/Infrastructure` | 88, 3 | Project-level reusable. Depends on `HostedTestFixture`, so it stays in this repository |
| `Catalog.Testing` stores and `CatalogApiTestHost` | `tests/ViajantesTurismo.Catalog.Testing/Infrastructure` | shared by Catalog unit, API and behavior suites | Project-level reusable. Catalog ports only |
| `TestImageTextGenerator` | `PandaBear.SharedKernel.Testing.AI` | Catalog unit and API suites | Shared fixed-result and request-capture fake |
| `GatedChunkContent`, `SlowUpload`, `RawHttpUpload`, `RequestLifetimeProbe` and related wire probes | `PandaBear.SharedKernel.Testing.Http` and `Testing.AspNetCore` | shared by upload wire tests | Shared. The repository keeps only `ScanRecorder` and `WireTimeout` in `tests/ViajantesTurismo.UploadWire.Testing` |

## Shared helper choices

- **`AppHostPostgreSqlFixture`.** One definition lives in `tests/ViajantesTurismo.AppHost.Tests/Infrastructure`,
  together with `PostgreSqlTestServerFixtureTestQueries`, for the Admin and Management suites. Both fixture test
  classes stay because their traits and assertions differ.
- **Clocks.** Catalog tests use the repository's `FakeTimeProvider`; there is one fake clock.
- **Output cache store.** The Catalog API service tests use the SharedKernel `RecordingOutputCacheStore`.
- **Cancellation and disposal test streams.** Tests use the SharedKernel `BlockingReadStream`,
  `GatedChunkReadStream`, `TrackingReadStream` (with `MaxBytesPerRead`), `ThrowingReadStream` and
  `DisposalTrackingStream`. The upload wire tests use SharedKernel's `ReadObservingStream` for borrowed request
  bodies. The application-owned lifetime probe records the read sizes, cancellation, and completion for the
  selected route.
- **Outbox and dispatcher captures.** Tests use the SharedKernel `CapturingIntegrationEventOutbox` and
  `RecordingDomainEventDispatcher`.
- **Temporary directories.** Tests use the SharedKernel `TemporaryDirectory`.
- **Logger captures.** Tests use the SharedKernel `RecordingLogger` and `RecordingLoggerProvider`.
- **Upload malware scanner doubles.** The Catalog Branding and Admin import Kestrel tests use the
  SharedKernel `TestMalwareScanner` and `CallProxy`. Their local probes record application-specific
  facts about the spooled intake lease, request cancellation and when the client sent each chunk.
- **Image text generator.** The Catalog API and unit suites use the shared `TestImageTextGenerator`.
  Catalog's tests supply their own accessibility-draft scenarios, sample text and failure cases.
- **Browser files and distributed caches.** Tests use the SharedKernel `FakeBrowserFile` and
  `ThrowingDistributedCache`. Stream form files and blocking-first distributed caches stay local because the
  shared types do not cover them.
- **HTTP handler stubs.** The branding handlers use the SharedKernel `TestHttpMessageHandler` and
  `DelegateHttpMessageHandler`. The audience token handlers and the payment page handler stay local because they
  need unbounded, request-dependent or delegating behavior that a queued response cannot express.

## Rejected consolidations

- **Admin API helpers.** `ToursApiHelper`, `BookingsApiHelper` and `CustomersApiHelper` encode Admin routes and DTO shapes.
  Moving them into a shared library would leak
  application knowledge. They also have no second consumer outside this repository.
- **UI and Playwright helpers.** Page abstractions and browser helpers follow the markup of one
  application. Only the generic browser plumbing is a library candidate, and SharedKernel already
  provides it.
- **Area-specific values.** Sample customers, tours, prices and dates stay with the area that owns
  them. Merging them into one data class would create a junk drawer and hide which value matters to
  which test.
- **Broad reset, fixture and container abstractions.** A single base fixture or reset helper across
  Admin, Catalog and Management would couple suites that start different services and have different
  isolation needs. Share only narrow, proven pieces such as the database pool and schema reset.
- **Moving `AppHostPostgreSqlFixture` to SharedKernel.** It depends on the application-specific
  `HostedTestFixture`. Extracting it needs a connection-string abstraction that two callers in one
  project do not justify.
- **Replacing Admin `FakeTimeProvider` with a generic clock fake.** Callers rely on `ReadCount` and
  `AutoAdvance`, which a plain clock fake does not provide.
