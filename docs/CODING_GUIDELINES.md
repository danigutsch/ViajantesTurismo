# C# Coding Guidelines

Coding standards and conventions for C# development in ViajantesTurismo projects.

## Project Configuration

### Language & Framework

- **Target Framework:** .NET 11.0 (`net11.0`)
- **Language Version:** the SDK default for `net11.0` (no `LangVersion` override)
- **Nullable Reference Types:** Enabled (`<Nullable>enable</Nullable>`)
- **Implicit Usings:** Enabled (`<ImplicitUsings>enable</ImplicitUsings>`)
- **Warnings as Errors:** Enabled (`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`)
- **Code Analysis:** All rules enabled, latest level (`<AnalysisMode>All</AnalysisMode>`)

### EditorConfig

All projects use `.editorconfig` for consistent formatting. Key settings:

- **Indentation:** 4 spaces, no tabs
- **Line Endings:** LF
- **Max Line Length:** 200 characters
- **Final Newline:** Required in all files

## Naming Conventions

### Casing Rules

| Element               | Casing                     | Example                              |
|-----------------------|----------------------------|--------------------------------------|
| Namespace             | PascalCase                 | `ViajantesTurismo.Admin.Domain`      |
| Class, Record, Struct | PascalCase                 | `Tour`, `BookingCustomer`            |
| Interface             | PascalCase with `I` prefix | `ITourStore`, `IUnitOfWork`          |
| Method                | PascalCase                 | `Create()`, `UpdateSchedule()`       |
| Property              | PascalCase                 | `Identifier`, `CurrentCustomerCount` |
| Public Field          | PascalCase                 | `MaxPrice` (constants)               |
| Private Field         | camelCase with `_` prefix  | `_bookings`, `_includedServices`     |
| Parameter             | camelCase                  | `identifier`, `startDate`            |
| Local Variable        | camelCase                  | `result`, `tour`                     |
| Const                 | PascalCase                 | `MaxNameLength`                      |

### Governed configuration literals

Production C# builds load [the application catalog](../.config/GovernedLiterals.txt) as a Roslyn
additional file. SKSTYLE012 reports an exact string that duplicates a registered canonical constant.
SKSTYLE013 reports invalid catalog entries. The catalog records each value, its assembly name, and
the fully qualified field published by its owner. The initial entries cover .NET host environment
names, API authentication keys, and ClamAV configuration keys.

Use the owning constant in application code. The `validate / Build` job checks that every owner exists
and that production C# does not duplicate or redirect a registered constant, including owners
resolved from the pinned SharedKernel packages. To validate an intentional compatibility alias,
add its declaring assembly and field to the catalog with a fourth column explaining the exception,
its owner, and review date. Use the canonical value by reference in the alias initializer.
Test fixtures, generated C# files, configuration files, and AppHost environment forms that use
double underscores are outside the check.

### Specific Conventions

**Asynchronous methods:** Do not use the `Async` suffix. Name methods for their
intent whether they are synchronous or asynchronous.

The repository's SharedKernel style analyzer backs this rule with `SKSTYLE001`.

Declare a method that returns another call's task `async` and await it. A method that returns the
task directly is missing from exception stack traces, throws synchronously instead of through the
task, and leaves its `using` and `try` scopes before the task completes. `SKSTYLE021` enforces this
and offers a code fix. Completed or stored tasks (`Task.CompletedTask`, `Task.FromResult`, a field)
may be returned directly.

**Error Classes:** Suffix with `Errors`

```csharp
public static class TourErrors { }
public static class BookingErrors { }
```

**Domain Events:** Past tense + `DomainEvent` suffix

```csharp
public sealed record TourCreatedDomainEvent(Guid TourId);
public sealed record BookingConfirmedDomainEvent(Guid BookingId);
```

**Integration Events:** Past tense + `IntegrationEvent` suffix

```csharp
public sealed record TourCreatedIntegrationEvent(Guid TourId, string Name);
```

**Value Objects:** Descriptive noun, often compound

```csharp
public sealed record TourScheduleDefinition(DateOnly StartDate, DateOnly EndDate);
public sealed class TourCapacity : ValueObject { }
```

## File Organization

### Namespace Declaration

Use file-scoped namespaces (enforced by EditorConfig):

```csharp
using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Tours;

public sealed partial class Tour : IAggregateRoot<Guid>
{
    public Guid Id { get; private init; }
}
```

### Using Directives

- **Placement:** Outside namespace (enforced by EditorConfig)
- **Order:** System → third-party → project namespaces
- **Implicit Usings:** Enabled globally

### File Structure

Order: Using directives → Namespace → XML docs → Type declaration → Private fields →
Constructors (private first) → Public properties → Public methods (factory first) → Private methods

Keep one top-level C# type per hand-written source file. When extracting helpers, fakes, builders,
or test plumbing, move them to their own clearly named files instead of adding file-local helper
types beside the primary type.

## Code Style

### Expression Bodies

`.editorconfig` prefers expression bodies for properties, indexers, accessors, and lambdas, and block bodies for
methods, constructors, operators, and local functions. The method and constructor preferences are `silent`, so the
build does not enforce them; use an expression body for a short method that is one expression and a block body
otherwise:

```csharp
public int AvailableSpots => Capacity.AvailableSpotsAt(CurrentCustomerCount);
public bool IsFullyBooked => Capacity.IsFullAt(CurrentCustomerCount);
public bool IsFullAt(int customerCount) => customerCount >= MaxCustomers;
```

### Pattern Matching

Prefer pattern matching over explicit casts. Use switch expressions where appropriate:

```csharp
if (obj is Tour tour) { return tour.Identifier; }

var message = status switch
{
    BookingStatus.Pending => "Awaiting confirmation",
    BookingStatus.Confirmed => "Booking confirmed",
    _ => throw new ArgumentOutOfRangeException(nameof(status))
};
```

### Null Handling

- **Nullable Reference Types:** Enabled globally, use `?` for nullable types
- **Null-coalescing:** Prefer `??` and `??=` operators
- **Null-conditional:** Use `?.` for null propagation

### Guard Clauses at Public Boundaries

Guard public entry points and fail fast for invalid caller input.

- Use `ArgumentNullException.ThrowIfNull(value);` for required references
- Use `ArgumentException.ThrowIfNullOrWhiteSpace(value);` for required strings
- Use `ArgumentOutOfRangeException` for invalid ranges

Guard once at the boundary. Use `Result` for expected business validation.

```csharp
public async ValueTask<Result<Guid>> Handle(CreateTourCommand command, CancellationToken ct)
{
    ArgumentNullException.ThrowIfNull(command);

    // ...
}

public static string NormalizeIdentifier(string value)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(value);
    return value.Trim().ToUpperInvariant();
}
```

### String normalization and database comparisons

Normalize strings at input boundaries only when the domain defines a canonical value. Reuse existing
sanitizers such as `StringSanitizer.Sanitize` before adding new trimming or normalization code. Examples:

- trim leading/trailing whitespace before persistence
- normalize Unicode through `StringSanitizer` for user-entered text
- uppercase fixed business codes only when the code format requires uppercase

Do not use `ToLower`, `ToLowerInvariant`, `ToUpper`, or `ToUpperInvariant` inside EF Core queries to
force case-insensitive matching or ordering. EF Core warns this can prevent index usage. If a database
query needs case-insensitive equality or ordering, define that behavior in the database schema instead:

- prefer a database or column collation that matches the required comparison behavior
- for PostgreSQL, prefer an ICU nondeterministic collation for case-insensitive or accent-insensitive text
- consider PostgreSQL `citext` only when collations are not suitable
- use `EF.Functions.Collate` only for narrow query-specific exceptions, and verify the query plan because
  an explicit query collation can make indexes unusable when it differs from the indexed collation

If case-insensitive behavior is not a requirement, keep exact stored values and test the exact-match
contract. For URL slugs in the Catalog read model, the current contract is exact match after sanitization;
case-insensitive URL uniqueness would require a schema-level collation or type change plus migration.

References:

- [EF Core collations and case sensitivity](https://learn.microsoft.com/ef/core/miscellaneous/collations-and-case-sensitivity)
- [Npgsql collations and case sensitivity](https://www.npgsql.org/efcore/misc/collations-and-case-sensitivity.html)
- [PostgreSQL collation support](https://www.postgresql.org/docs/current/collation.html)
- [PostgreSQL citext](https://www.postgresql.org/docs/current/citext.html)

### Primary Constructors

Prefer primary constructors for simple classes and for injected dependencies:

```csharp
public sealed record TourScheduleDefinition(DateOnly StartDate, DateOnly EndDate);

public sealed class CreateTourCommandHandler(ITourStore tourStore, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateTourCommand, Result<Guid>>
{
}
```

### Collection Expressions

Use collection expressions (`[]`) for initialization:

```csharp
private readonly List<Booking> _bookings = [];
private string[] _services = ["Hotel", "Breakfast"];
_includedServices = [.. includedServices]; // Spreading
```

### Line Breaking

Keep arguments on one line if they fit (200 char limit). When breaking, put **one argument per line**:

```csharp
// ✅ Single line
var result = Tour.Create(identifier, name, startDate, endDate);

// ✅ Multi-line: one argument per line
var booking = tour.AddBooking(
    customerId,
    bikeType,
    roomType);
```

### Braces

Always use braces for control flow statements (EditorConfig enforces).
Put the opening brace on a new line (`csharp_new_line_before_open_brace = all`); `dotnet format` enforces it.

### Type Declarations

- **Explicit types** for domain objects (clarity over brevity): `Tour tour = result.Value;`
- **`var`** for obvious types (LINQ, constructors): `var bookings = _bookings.ToList();`

### Internal members

- Only test projects see internal members of another project. Declare each grant as an `InternalsVisibleTo` item in the
  project file, with a friend name that ends in `Tests` or contains `.Tests.`. `SKSTYLE030` fails the build on every other
  grant, in a project file or an attribute.
- Libraries, hosts, tools, and test support projects (`*.Testing`) use the public API. When one of them needs more, first
  move the code to its only user; otherwise publish the smallest deliberate member that keeps every business rule.
- An aggregate whose state is stored as a protected snapshot publishes one immutable snapshot type, `ExportState`, and
  `Restore`, which validates the snapshot and fails when it is inconsistent. Snapshot collections are `ImmutableArray<T>`,
  and every snapshot type overrides `ToString()` so that it shows no stored value.

## Documentation

### XML Documentation

All public APIs must have XML documentation.
Required tags: `<summary>`, `<param>`, `<returns>`, `<remarks>` for aggregates.

Document stable caller-visible exception conditions with `<exception>` tags. Follow the
[exception documentation guide](EXCEPTION_DOCUMENTATION.md) for guards, cancellation, Results,
and provider-specific failures; do not promise incidental implementation exceptions.

```csharp
/// <summary>Creates a new <see cref="Tour"/> with validation.</summary>
/// <param name="identifier">Unique business identifier.</param>
/// <returns>Result containing the tour or validation error.</returns>
public static Result<Tour> Create(Guid id, TourDefinition definition) { }
```

### Code Comments

Comments inside method, constructor, accessor, and local-function bodies are reported by `SKSTYLE031`. Say it in code
first; a comment is the last resort for a reason that code cannot carry.

- **Name it.** Replace a comment that says what a block does with a descriptive variable, method, or named constant.
    Extract a private method when the block deserves a name.
- **Document the member.** A reason that holds for a whole method or type belongs in its XML documentation
    (`<summary>` or `<remarks>`), which tooling shows to callers.
- **Assert it.** In tests, put what is expected and why into the test name or the assertion message. The only body
    comments in a test are the bare `// Arrange`, `// Act`, and `// Assert` markers.
- **Keep a reason, prefixed.** When a reason or a non-obvious consequence cannot be expressed in the code, write
    `// WHY: <reason>`. For a limitation of a tool, library, or platform that the code works around, write
    `// WORKAROUND: <what is worked around, and when it can go>`. Continuation lines of the same comment are allowed. The
    prefix makes each remaining comment deliberate and easy to review.
- **Never restate.** A comment that repeats the code, narrates a step (`// Loop over the items`), or marks a
    section is deleted.
- **No references.** Do not name ADRs, issues, pull requests, or links in a comment; they go stale and the link
    check does not read code. Write the reason itself; the rationale of a project-specific decision lives in the ADR,
    and the code or documentation that depends on it states what it needs.

```csharp
// Instead of a comment that explains a name:
// An unknown role becomes None, which the change rejects as a validation failure.
var role = Parse(request.Role);

// name the outcome in code:
var roleOrNone = ParseOrNone(request.Role);

// Keep a comment only when the code cannot say it:
// WHY: the provider confirms the role after the first sign-in, so a missing claim is not an error here.
```

## Immutability

- **Value Objects:** Always immutable: a `record`, a readonly struct, or a sealed class derived from `ValueObject`
- **Entities:** Mutable via methods returning `Result`; setters stay private (`SKDOM001`)
- **Collections:** Store as a private `List<T>`, expose as `IReadOnlyCollection<T>`, or `IReadOnlyList<T>` when order matters (`SKDOM002`)
- **DTOs:** Use `init` and `required` for immutable initialization

```csharp
public sealed record TourScheduleDefinition(DateOnly StartDate, DateOnly EndDate);

public sealed partial class Tour : IEntity<Guid>
{
    public Guid Id { get; private init; }

    private readonly List<Booking> _bookings = [];
    public IReadOnlyList<Booking> Bookings => _bookings.AsReadOnly();
}

public sealed class TourDto
{
    public required string Identifier { get; init; }
}
```

See the [rich domain model guide](domain/RICH_DOMAIN_MODEL.md) for encapsulation, purity, and behavior-placement rules.

## Error Handling

Use the Result pattern for expected failures. Throw exceptions only for programmer errors,
system failures, or invariant violations. See [DOMAIN_VALIDATION.md](DOMAIN_VALIDATION.md) for details.

Exceptions are the .NET default for failures. This repository returns `Result` for expected validation and business
failures so that the failure path shows in the signature and in tests, and so that a validation failure does not pay
for an exception.

```csharp
// ✅ Return Result for validation
public static Result<PaymentMoney> Create(decimal amount, Currency currency) =>
    amount >= 0 && decimal.Round(amount, 2) == amount
        ? Result.Ok(new PaymentMoney(amount, currency))
        : FinancialErrors.Invalid("amount").ConvertError<PaymentMoney>();

// ✅ Throw for invariant violations
if (_bookings.Count > Capacity.MaxCustomers)
    throw new InvalidOperationException("Invariant violated");
```

Use argument exceptions for invalid caller input and `Result` for expected business validation.

Use `Result<T>.Map` for a direct success projection when the input is a validated result and
the requested success status is `Ok`. Use `Option<T>.Map` to project a present value while
preserving absence. Keep explicit control flow for ordered effects, multiple validation steps,
and cases where a default result would otherwise change how the method fails.

When migrating a call site, compare both the successful value and the failure details. For
example, Catalog tour presentation projects the sanitized domain value into the update record
and preserves its field errors.

## Logging

Production logging should use source-generated `LoggerMessage` methods for stable event IDs, event
names, message templates, severity, and structured fields.

```csharp
internal static partial class DatabaseInitializationWorkerLogger
{
    [LoggerMessage(1, LogLevel.Information, "Starting database initialization...")]
    public static partial void InitializationStarted(this ILogger logger);
}
```

- Do not call `ILogger.Log`, `LogInformation`, `LogWarning`, `LogError`, or similar direct logging
  extension methods in production code when a source-generated logging method can express the event.
- Keep `EventId`, `EventName`, `Level`, and `Message` explicit for logs consumed by operators,
  dashboards, alerts, or support workflows.
- Use static message templates with named placeholders. Placeholder names are structured field
  contracts.
- Do not pass exception objects, messages, or stack traces to production logs. Emit a bounded
  exception type field when operators need failure classification.
- If source generation cannot express a needed logging shape, keep the exception local and documented
  in code near the call site.

## Testing

Keep methods focused, avoid static dependencies, use interfaces for repositories.
See [TEST_GUIDELINES.md](TEST_GUIDELINES.md).

## Endpoint mapping

- Keep `Program.cs` focused on host setup, middleware order, and top-level calls.
- Put app-specific route/component/static asset mappings in one or more nearby `*Endpoints.cs` files.
- Name the extension `Map<Area>Endpoints` and call it before `MapHealthEndpoints()`.
- Choose route, query, header, form, body, and stream inputs by the
  [API request shape policy](API_REQUEST_SHAPES.md); `[AsParameters]` alone does not mean query binding.
- Preserve existing route templates, middleware order, authorization, validation, and contracts.
- Do not add endpoint registries, reflection scanning, or framework layers for simple mappings.

## Service boundaries

Admin.Api and Catalog.Api do not call each other over ordinary HTTP. They communicate through a versioned
integration event, explicitly approved gRPC, or an in-process module call. The SharedKernel `SKASPNET002` analyzer
reports a named or typed HTTP client, a base address, or a request URI in one API that names the other.

The rule reads the services from [the service-boundary catalog](../.config/ServiceBoundaries.txt), which
`Directory.Build.props` passes to every project under `src/`. Each service lists its API assembly, its Aspire
resource name and the constant that holds it, and the namespaces and types of its HTTP clients. Catalog.Api hosts
the Branding routes, so Branding clients belong to the Catalog service. `SKASPNET003` reports a catalog row that
cannot be used; `SKASPNET002` reports nothing until that row is corrected. Add a row when an API gains a resource
name or a client namespace.

The rules accept no suppression. `NoWarn`, `.editorconfig` severities, `WarningsNotAsErrors`, pragmas,
`SuppressMessage` attributes, rule sets, extra analyzer configuration files, and disabled analyzer execution do not
hide them, and `dotnet repo verify-analyzer-policy` fails on every file that tries, as the `analyzerPolicy` section of
`.config/sharedkernel-repo.json` configures.

### Query services

Query services return materialized DTOs: a single DTO, a bounded list, or a page DTO such as `GetTourPageDto`. Never
return `IQueryable<T>` across a layer or service boundary, because it leaks EF Core query behavior and lets callers
build unbounded queries. Lists that grow with business data are paged and sorted on the server.

## Tool wrappers

Projects under `scripts/` named `*.Tool` are thin wrappers: they parse arguments, load configuration, compose
dependencies, write output, and select an exit code. Each references `PandaBear.SharedKernel.CommandLine.Analyzers`
as a private analyzer package. `SKCLI001` reports an HTTP request that the tool sends itself, and `SKCLI002` reports
a type besides the type of its entry point. Move both into a project under `src/`.

## Native AOT Compatibility

### Project configuration

Projects under `src/` inherit AOT analysis by default from `src/Directory.Build.targets`.
Do not repeat the inherited setting in individual project files.

Projects that cannot support the promise must opt out explicitly and state why:

```xml
<PropertyGroup>
  <!-- EF Core DbContext and migrations are not Native AOT-compatible. -->
  <IsAotCompatible>false</IsAotCompatible>
</PropertyGroup>
```

API projects should additionally enable the Request Delegate Generator:

```xml
<PropertyGroup>
  <EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
</PropertyGroup>
```

**Note:** `IsAotCompatible=true` implicitly sets `IsTrimmable=true`, enabling both trim and AOT analyzers.

### Runtime endpoint binding

Prefer handler signatures and mapping calls that the Request Delegate Generator can bind at compile time.
Admin and Catalog build with the SharedKernel `SKASPNET001` analyzer. It checks the effective framework
mapping method after source generation and reports the missing annotations on a runtime-bound mapping.

If the endpoint needs runtime binding, keep it in a named mapping method and record the reason in the
review. Use the companion code fix to add the matching `RequiresDynamicCode` and
`RequiresUnreferencedCode` attributes. Check that the method and its callers support the resulting
trimming and Native AOT constraints before accepting the fallback.

### JSON Serialization

Use source-generated JSON serializers instead of reflection-based serialization:

```csharp
// ✅ CORRECT - Source-generated serializer
[JsonSerializable(typeof(TourDto))]
[JsonSerializable(typeof(CustomerDto))]
internal partial class AppJsonSerializerContext : JsonSerializerContext { }

// Register in Program.cs
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

// ❌ WRONG - Reflection-based serialization
JsonSerializer.Serialize(dto); // Uses reflection at runtime
```

**Note:** Only list top-level types in `[JsonSerializable]` attributes.
The source generator automatically discovers and generates serializers for member types.

### Validation Patterns

Avoid custom validation attributes that use reflection. Instead, implement `IValidatableObject`:

```csharp
// ✅ CORRECT - IValidatableObject pattern
public record TourDto : IValidatableObject
{
    public required int Duration { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Duration < TourConstraints.MinDuration)
        {
            yield return new ValidationResult(
                $"Duration must be at least {TourConstraints.MinDuration} days.",
                [nameof(Duration)]);
        }
    }
}

// ❌ WRONG - Custom validation attribute (uses reflection)
[TourDurationRange]
public required int Duration { get; init; }
```

### PostgreSQL data access

- Application projects define persistence ports for their use cases; Infrastructure implements them. Do not add a
  generic repository over EF Core or Npgsql.
- When EF Core and raw Npgsql adapters run in one process against the same database, share one `NpgsqlDataSource`
  per connection string so they share one connection pool. Keep `DbContext` instances short-lived.
- The [PostgreSQL access policy](adr/20260707-postgresql-access-policy.md) decides which workloads use EF Core and
  which use raw Npgsql.

### EF Core Migrations

Create EF Core migrations from the model whenever possible. Use the owning project as both the
migration project and startup project. Its design-time factory reads the connection string that Aspire supplies and
needs none for the commands that only read the model:

```bash
dotnet tool run dotnet-ef -- migrations add <MigrationName> \
    --project <OwningProject> \
    --startup-project <OwningProject> \
    --context <DbContextName>
```

- Change the domain model and EF configuration first, then scaffold the migration with `dotnet ef`.
- Review scaffolded migrations before committing, but do not hand-write migrations by default.
- Hand-edit migration code only when EF cannot infer intent, such as data-preserving transforms,
  data-safety preconditions, column renames that would otherwise become drop/add operations, or database
  objects outside the EF model. Keep the customization minimal, explain why EF cannot scaffold it, and cover
  the apply, rollback, and guarded failure paths with database integration tests.
- Do not hand-edit migration timestamps, designer files, or model snapshots. For migration-tree conflicts,
  remove the unshared migration with `dotnet ef migrations remove`, integrate the other branch, then scaffold
  the migration again. Reapply any reviewed custom migration code after scaffolding.
- Generate and inspect the migration SQL before deployment, especially when EF warns about possible data loss.
- Prefer model-driven constructs for dynamic concepts, such as owned collections for localized variants,
  instead of hardcoded per-language columns.
- Keep generated migration files in source control with the model snapshot.

Schema changes ship only as EF Core migrations. No application applies them, so application identities need no rights to
change the schema. The AppHost applies them during a local run with `dotnet ef database update`, and
`dotnet tool run aspire publish` writes a migration bundle and an idempotent SQL script for each context:

- Deploy the bundle by default. It needs no SDK or source, takes EF Core's migration lock and runs EF Core seeding.
- Deploy the script when somebody must approve or change the SQL first. It takes no migration lock and runs no EF Core
  seeding.
- Make a change that every database needs in the migration, with `migrationBuilder.Sql`. Then the bundle, the script and
  the tests all contain it. Edit a script only for one particular database.

The [deployment steps](../src/ViajantesTurismo.DatabaseInitializer/README.md#apply-migrations-in-a-deployment) describe
how to run both. The
[package guide](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/src/SharedKernel/SharedKernel.Aspire.Hosting.EntityFrameworkCore/README.md#deploy-with-the-bundle-or-the-script)
compares them.

A new migration-owning context needs a `WithEFMigrations` call in the AppHost; `DatabaseMigrationModelTests` fails without
one. EF Core restores a bundle for the runtime of the build machine, so the lock files of the projects in a bundle must
list `linux-x64`. The [database initializer guide](../src/ViajantesTurismo.DatabaseInitializer/README.md#design-time-ef-core)
lists the owning projects and the offline validation commands.

#### Initial migrations and custom SQL

Each migration-owning context (`AdminWriteDbContext`, `CatalogDbContext`, `BrandingDbContext`,
`ManagementSecurityDbContext`) has one `Initial*` migration, and later migrations build on it. The transport and read
contexts use their owners' schemas and migration histories.

DDL that the EF model cannot express lives in one static helper per context: `AdminSchemaSql`, `CatalogSchemaSql` and
`BrandingSchemaSql` in the owning Infrastructure project. The `Initial*` migration calls the helper's `Apply` at the end
of `Up` and, where the helper has one, its `Revert` at the start of `Down`, so a rescaffolded `Initial*` migration needs
only those calls added back. The helpers hold:

- Admin: the `LC_CTYPE` guard for customer email uniqueness, the stored generated `ActiveFinalized` column of
  `document_workflow.revisions` with its deferrable `UQ_revisions_ActiveFinalizedLineage` constraint, the booking
  eligibility, document audit, payment history and disposition history triggers, the `document_maintenance` scheduler
  tables, and the `Down` guard that refuses to erase payment or disposition history.
- Catalog: the `event_sourcing` event store, its two Gallery status indexes, the trigger that records the address and the
  last publication change of each tour stream in `CatalogTourStreams`, and the Branding payload size check on
  `messaging.transport_messages`.
- Branding: the payload size check on `branding.outbox_messages`.

Provider-owned DDL, such as the event store and the scheduler tables, is a frozen copy of what the SharedKernel
provider creates. Tests compare each copy with the provider, so a provider change fails until a new migration carries
it. A later change to non-model DDL is a new migration with its own `migrationBuilder.Sql` call.

A database created from another migration history cannot be upgraded. Local data is ephemeral by default, so stopping
and starting `dotnet tool run aspire run` creates an empty PostgreSQL server and the AppHost applies the
migrations. Recreate any volume kept with `AppHost:PersistentData` (see "Local data" in
`src/ViajantesTurismo.AppHost/README.md`) and the `seaweedfs-data` volume, whose media objects point at rows of the
removed database, for example with `podman volume rm seaweedfs-data`. Keep `clamav-definitions`, which only caches
virus definitions.

References: [EF Core migrations overview](https://learn.microsoft.com/ef/core/managing-schemas/migrations/),
[managing migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/managing),
[migrations in team environments](https://learn.microsoft.com/ef/core/managing-schemas/migrations/teams),
[applying migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying), and
[owned entity collections](https://learn.microsoft.com/ef/core/modeling/owned-entities#collections-of-owned-types).

### Caller-sent identifiers for created records

The caller chooses the identifier of every record it creates and sends it in the request. Nothing in the process
replays a command, so a repeat is always a new request from the caller, and the identifier shows that it is one.

- A create request carries a required identifier. An empty `Guid` is a `400` validation problem. Use a UUID version 7,
    as `Guid.CreateVersion7()` creates.
- Domain factories take the identifier as a required argument. They have no optional identifier and create none.
- EF Core declares the key `ValueGeneratedNever()`. Do not use identity columns for these records, or rely on EF Core
    to generate a `Guid` on add. `ClientGeneratedKeyConventionTests` fails when a non-owned entity of the Admin,
    Branding or Catalog model has a key generated on add.
- A repeated create fails with `409 Conflict` and the problem code `already_created`. The handler checks for the
    identifier first, and the primary key decides between two requests that run at the same time. The key of such a
    record has a unique rule, `entity.HasKey(...).HasUniqueRule(...)`. In Admin the rule is
    `AdminUniqueRules.CallerSentId`. The key of a hold has its rule from SharedKernel, `DispositionHoldUniqueRules.HoldId`.
- `AdminUniqueRules` maps each unique rule to the error that the handler returns when it finds the same conflict first,
    and `AdminUniqueViolationBehavior` answers with it after the rollback. Handlers do not catch a unique violation.
    Catalog stores save through `SaveChangesAsResult` or name the rule in their own exception.
- A key or a unique index that only a lost race can violate, because the command looks for the other record first, has the
    rule `AdminUniqueRules.LostRace`. The answer is then `concurrency_conflict`, as for a [record version](#record-versions).
- Any other conflict, such as a key that another entry uses, has a different problem code. Clients decide by the code,
    never by the message. See [Repeated creates](API_CLIENT_BOUNDARIES.md#repeated-creates).
- An operation that already carries an `Idempotency-Key` or a request identifier does not take a second one. The key
    or the request identifier names the operation, and the server chooses the identifiers of the rows it writes.
- The server chooses identifiers that no caller addresses: audit records, domain events, object keys, correlation
    identifiers and revisions inside an aggregate.

### One attempt per command

Every command runs once. The EF Core execution strategy does not retry in any context: each Aspire Npgsql registration
sets `DisableRetry`, and the registration tests check the resulting strategy. A lost race, a deadlock or a dropped
connection fails the request, and the caller decides whether to send it again. When a connection drops during a commit,
the outcome is unknown. The caller then repeats the request with the same identifier and learns whether the first one
succeeded.

Outbound HTTP clients retry only safe methods. See [API client boundaries](API_CLIENT_BOUNDARIES.md). Durable
messaging keeps its own retries in the outbox and the transport, outside the command.

Catalog code does not repeat work in a loop after a conflict, and it takes no lock to avoid one. The stream
revision, concurrency tokens and unique indexes decide a race, and the loser fails. An integration event handler lets the
exception out: the transport delivers the message again after 1, 2, 4 and up to 256 seconds, and poisons it after
`IntegrationEventConsumerLimits.MaxConsumeAttempts` failures. A handler must therefore be safe to run twice.

### Record versions

A versioned record has a `Version` that its EF Core configuration declares with `IsRecordVersion()`. Every save that
changes the record or one of its parts raises it by one. The parts are the owned types and the entities with a required
foreign key to the record or to another part:

| Context | Record | Parts that raise its version |
| --- | --- | --- |
| Admin | Tour | Its owned values and its bookings |
| Admin | Booking | Its owned values and its payment history |
| Admin | Customer | Its owned values |
| Admin | Payment account | Its revisions and reviews, which are stored in its own row |
| Admin | Document lineage | Its revisions, their fields, sealed artifacts and payment instructions, and the reviews of payment instructions |
| Admin | Staff directory | Its members |
| Admin | Data-subject request | Its own row |
| Admin | Hold release request | Its own row |
| Admin | Recovery of the Branding projection | Its own row |
| Catalog | Public content entry | Its language variants |
| Catalog | Photo credit | Its own row |

Two commands that read the same version cannot both commit. The one that saves last fails with `409 Conflict` and the
problem code `concurrency_conflict`, and the caller reads the record again.

- A domain method does not raise the version, and a handler does not lock the row.
- The options of a context with these records call `UseRecordVersions()` after every other interceptor.
- Save through `IUnitOfWork.SaveEntities` in Admin, and through `SaveChangesTranslatingConflicts` in Catalog. A plain
  `SaveChangesAsync` reports a lost race as a database error, which the caller sees as a `500`. `AdminSaveTests` refuses
  one in the Admin projects.
- Change these records through the change tracker. `ExecuteUpdate`, `ExecuteDelete` and raw SQL skip the version. A
  set-based deletion of document revisions raises the versions of their lineages itself, before it deletes them.
- Load the record before you change one of its parts. The save fails when a part changes and its record is not loaded.
- A new entity with a required foreign key to one of these records is a part of it. When it only references the record,
  add `RaisesRecordVersion(false)` to the relationship, as the payment instruction does for its booking and its account.
  `RecordVersionTests` fails until you list the foreign key.
- A row that belongs to a record only in some cases calls `MarkRecordChanged()` on the entry of the record, where the
  row is added. The review of a payment instruction does this in `PaymentInstructionStore`.
- A booking raises the version of its tour, because the capacity, the dates and the currency of the tour depend on it. A
  payment changes none of these, so `PaymentHistoryStore` raises the version of the booking only. A payment therefore
  conflicts with a change of its own booking, and not with an edit of the tour or a payment for another booking.
- A decision that depends on a record it does not change calls `RequireUnchanged` on the store of that record. The save
  then fails when the record changed, and the version stays the same. Approving a payment instruction needs this for the
  booking and the payment account.
- Do not protect an invariant with an advisory lock or a locking read. Give the record that owns the invariant a
  version, or let a unique index decide.
  The replay of the document disposition history is the one command that declares a transaction lock, because it compares
  the stored history with a file and changes records of many kinds.
- The version reaches a client as a strong `ETag` that `VersionEntityTag.Format` writes. An edit that replaces what the
  client read requires it in `If-Match`: `IfMatchCondition.TryRead` reads the header, and `PreconditionProblems` answers
  `428`, `400` and `412`. A typed client reports a `412` and a `428` as `HttpOutcomeKind.PreconditionFailed` and
  `HttpOutcomeKind.PreconditionRequired`.

Two records raise their own number before the save. `PublicMediaImage.NextVersion` gives the replacement of a stored
image its version, because the image store deletes the row and inserts the new one. The revision of the Branding settings
is also the key of their history and part of the published event.

### CreateSlimBuilder

For AOT-optimized API applications, use `CreateSlimBuilder` instead of `CreateBuilder`:

```csharp
// ✅ CORRECT - Slim builder for AOT
var builder = WebApplication.CreateSlimBuilder(args);

// ❌ WRONG - Full builder includes AOT-incompatible features
var builder = WebApplication.CreateBuilder(args);
```

`CreateSlimBuilder` excludes features incompatible with AOT
(hosting startup assemblies, IIS integration, EventLog logging, etc.).

### Known limitations

- Contracts, Domain, Application: compatible; inherit the `src/` AOT default.
- Api: compatible; inherits the `src/` AOT default and uses source generators.
- Infrastructure (EF Core): not compatible; EF Core DbContext and migrations block the AOT promise.
- Web (Blazor Server or Razor Components): not compatible; these project types are not Native
  AOT-ready.
- Aspire AppHost and migration orchestration: not compatible; orchestration and migration execution
  are not AOT targets.
- Roslyn analyzers, code fixes, and source generators: not compatible; `netstandard2.0` does not
  support `IsAotCompatible`.

## Performance

- Use `Span<T>` and `ReadOnlySpan<T>` for stack allocations
- Use `async`/`await` for I/O-bound operations
- Don't use `async void` except for event handlers
- Use `ConfigureAwait(false)` in reusable library code: CA2007 is a warning, and warnings are errors. `.editorconfig`
  sets CA2007 to `none` for the application and host paths (`Admin.Application`, `Catalog.Application`,
  `Admin.Infrastructure`, `Admin.Api`, `Catalog.Api`, `Management.Web`, `Public.Web`, `DatabaseInitializer`,
  `AppHost`) and for `tests/**`, so code there awaits without it

## Streams, uploads and binary data

Rules, sources, and examples are in [Upload and binary data guidelines](UPLOAD_AND_BINARY_DATA_GUIDELINES.md); the agent
checklist is the `io-streams` skill (`.agents/skills/io-streams/SKILL.md`). Non-negotiable:

- Never trust a declared content type, file name, or length. Allow-list the type, check the signature, and count received bytes.
- Keep a request size limit on every upload endpoint, and scan before decoding into domain state or storing.
- Check every `Stream.Read` result (`ReadExactly` or `ReadAtLeast`) and forward the request `CancellationToken`.
- Hand-written binary parsers use `long` arithmetic, compare declared lengths with the remaining length before seeking or
  allocating, bound iteration, and fail closed.
- Never expose `byte[]` properties on public types; use `ReadOnlyMemory<byte>` and keep `byte[]` internal to EF rows.
- Never log payload bytes, file names, or temporary paths.

## Related Documentation

Use the [documentation source-of-truth map](README.md#source-of-truth-map) for related repository guidance.
