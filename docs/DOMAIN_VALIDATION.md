# Domain Validation & Modeling Guidelines

Domain entities enforce their own invariants through factory methods and update operations, ensuring entities are never
in an invalid state. Use these conventions to keep the domain model consistent and testable.

## Ubiquitous Language

Maintain consistent terminology across code, API contracts, documentation, and Gherkin feature files. All domain terms
should have the same meaning everywhere they appear.

**Reference:** See `docs/domain/GLOSSARY.md` for the canonical domain vocabulary.

## Aggregates & Invariants

For each Aggregate, document:

- **Purpose**: What business capability it protects
- **Invariants**: Rules that must always hold (enforced atomically within the aggregate boundary)
- **Commands**: State-changing operations the aggregate handles
- **Events**: Domain events emitted on state changes
- **Policies**: Cross-aggregate/domain rules implemented as domain services or process managers

**Reference:** See the [aggregate documentation](domain/AGGREGATES.md).

## Domain Behavior & State Exposure

Expose domain state for display, mapping, persistence, serialization, or simple filtering only.
Business decisions such as readiness, lifecycle transitions, version compatibility, publishability,
and replacement safety belong behind intent-revealing domain methods or calculated domain facts.

Use enums for stable finite labels with little behavior. Use value objects for enum-plus-data or
enum-plus-rules. Use explicit transition methods or state objects only when states have different
allowed commands, transition rules, side effects, or errors.

**Reference:** See the [rich domain model guide](domain/RICH_DOMAIN_MODEL.md), which owns the detailed encapsulation and
behavior-placement rules.

## Application vs Domain Validation

Not all business rules belong inside aggregates. Use the right layer for the right rule:

- Domain invariants:
    - Pure rules that depend only on the aggregate’s own state
    - Enforced in factory methods and update operations
    - Examples: value ranges, state transitions, composition validity

- Application-level invariants:
    - Rules requiring persistence or cross-aggregate checks (e.g., uniqueness)
    - Enforced in application command handlers/services using repositories
    - Return Result/Result\<T> and are mapped to HTTP ProblemDetails in the API

Back every application-level uniqueness check with a database unique index or constraint. The check and the
insert are not atomic, so the index is the final guard against a concurrent duplicate. See
[Application-level Uniqueness Patterns](#application-level-uniqueness-patterns).

**Reference:** See [domain/AGGREGATES.md](domain/AGGREGATES.md) for detailed aggregate invariants and business rules.

## Result Pattern

All domain operations that can fail return `Result` or `Result<T>`.

**Reference:** See [PandaBear.SharedKernel.Results consumption](sharedkernel/development.md)
and [Error Handling](CODING_GUIDELINES.md#error-handling).

## Factory Method Pattern

Entities use static factory methods instead of public constructors:

```csharp
public sealed partial class Tour : IEntity<Guid>
{
    public Guid Id { get; private init; }

    public static Result<Tour> Create(Guid id, TourDefinition definition)
    {
        // Validate the definition and return failures as Result values.

        return new Tour(id, definition);
    }

    private Tour(Guid id, TourDefinition definition) { }

    [UsedImplicitly]
    private Tour() { }
}
```

**Principles:**

- Public factory method returns `Result<T>`
- Private constructor prevents unvalidated instances
- Validate before construction
- A private parameterless constructor only where EF Core cannot bind a constructor, such as aggregate roots with owned
  navigations or collections; scalar value objects use EF Core constructor binding
  (see [Purity](domain/RICH_DOMAIN_MODEL.md#purity))

## Validation Rules

Validation rules are enforced through factory methods and update operations. Each aggregate maintains
its own invariants.

**For specific validation rules and constraints, see:**

- [Aggregates Documentation](domain/AGGREGATES.md) - Detailed invariants for Tour, Customer, and Booking
- [Glossary](domain/GLOSSARY.md) - Domain terminology and enum definitions
- [Admin domain limits](../src/ViajantesTurismo.Admin.Domain/AdminDomainLimits.cs) - Admin domain validation limits
- [Catalog domain limits](../src/ViajantesTurismo.Catalog.Domain/CatalogDomainLimits.cs) - Catalog domain validation limits

**Example validation in factory method:**

```csharp
public static Result<Tour> Create(Guid id, TourDefinition definition)
{
    // Collect each failed rule, for example TourErrors.EmptyIdentifier() and
    // TourErrors.IdentifierTooLong(maxLength, actualLength), then convert them with ToResult<Tour>().

    // Additional validations...

    return new Tour(id, definition);
}
```

### Update Operations

Update methods return `Result`:

```csharp
public Result UpdateSchedule(DateOnly startDate, DateOnly endDate)
{
    var scheduleResult = TourSchedule.Create(startDate, endDate);
    if (scheduleResult.IsFailure)
    {
        return scheduleResult.ConvertError();
    }

    Schedule = scheduleResult.Value;
    return Result.Ok();
}
```

## Error Classes

Each aggregate has one static error class (`TourErrors`, `BookingErrors`, `CustomerErrors`) so that its messages,
fields and statuses live in one place. Each error is a single factory that returns `Result`:

```csharp
public static class TourErrors
{
    public static Result EmptyIdentifier() => Result.Invalid(
        detail: "Tour identifier cannot be empty or whitespace.",
        field: "identifier",
        message: "Identifier is required.");
}
```

Do not add a second `Result<T>` copy of an error. A factory that returns `Result<T>` collects errors in
`ValidationErrors` and calls `ToResult<T>()`, or converts a single error with `ConvertError<T>()`.

## Value Objects

Prefer whole values over primitives when they have domain meaning and business rules:

- **PaymentMoney**: Encapsulates a nonnegative two-decimal amount and its currency
- **TourSchedule**: Validates that the end date is after the start date
- **Discount**: Encapsulates discount type, amount, and reason with validation
- **BookingCustomer**: Groups customer ID, bike type, and bike price

**Principles:**

- Immutable with factory methods returning `Result<T>`
- Validation encapsulated inside the value object
- Correct structural equality: derive from `ValueObject`, or use a `record` or readonly struct

**Example:**

```csharp
public sealed class PaymentMoney : ValueObject
{
    private PaymentMoney(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static Result<PaymentMoney> Create(decimal amount, Currency currency) =>
        amount >= 0 && decimal.Round(amount, 2) == amount
            ? Result.Ok(new PaymentMoney(amount, currency))
            : FinancialErrors.Invalid("amount").ConvertError<PaymentMoney>();
}
```

**Reference:** See the booking pricing rules in [domain/AGGREGATES.md](domain/AGGREGATES.md#pricing-discounts-and-editability).

## Application-level Uniqueness Patterns

Enforce uniqueness constraints in the application layer using repositories. Typical cases:

- INV-CUST-001: Customer email must be unique
- INV-TOUR-001: Tour identifier must be unique

Repository methods:

```csharp
public interface ICustomerStore
{
    Task<bool> EmailExists(string email, CancellationToken ct);
    Task<bool> EmailExistsExcluding(string email, Guid excludeCustomerId, CancellationToken ct);
}

public interface ITourStore
{
    Task<bool> IdentifierExists(string identifier, CancellationToken ct);
}
```

Handler example (Update Customer):

```csharp
public async ValueTask<Result> Handle(UpdateCustomerCommand command, CancellationToken ct)
{
    var customer = await customerStore.GetById(command.CustomerId, ct);
    if (customer is null)
    {
        return CustomerErrors.CustomerNotFound();
    }

    if (await customerStore.EmailExistsExcluding(sanitizedEmail, command.CustomerId, ct))
    {
        return CustomerErrors.EmailAlreadyExists();
    }

    var revisionResult = customer.Revise(/* map DTOs to value objects here */);
    if (revisionResult.IsFailure)
    {
        return revisionResult;
    }

    await unitOfWork.SaveEntities(ct);
    return Result.Ok();
}
```

Testing strategy:

- Unit tests for handlers using fake repositories (in-memory collections)
- Behavior tests cover specification scenarios with fakes
- Integration tests ensure API returns RFC 7807 ValidationProblem responses

## Domain and contract limits

Domain validation and persistence limits live in domain-owned limit types:

```csharp
public static class AdminDomainLimits
{
    public const int MaxNameLength = 128;
    public const int MinimumTourDurationDays = 5;
    public const int MaxPrice = 100_000;
}
```

`ContractConstants` in `.Contracts.Application` describes external DTO/request limits only. Domain
projects must not reference `ViajantesTurismo.*.Contracts.*` projects. A contract constant that mirrors
a domain limit keeps the same name, and `ValidationLimitSynchronizationTests` fails when the two values
drift apart.

## API Integration

### API Boundary Validation

Keep API boundary validation close to the endpoint or request binding surface unless the rule is a
domain invariant or application invariant.

- Use DTO `DataAnnotations` and `IValidatableObject` for reusable contract shape rules.
- Use domain factories/update methods for business invariants and return `Result`/`Result<T>`.
- Use application handlers/services for persistence-backed checks such as uniqueness.
- Keep endpoint-only checks, such as upload content type, file extension, and multipart request limits,
  in the endpoint slice that consumes the request.
- Choose route, query, header, form, body, and stream binding by the
  [API request shape policy](API_REQUEST_SHAPES.md); validation ownership does not imply body binding.
- Prefer typed Minimal API results (`TypedResults` and `Results<T1, TN>`) so OpenAPI metadata stays precise.
- Return RFC 7807 problem details for API validation failures.
- Do not create standalone validation classes for a single endpoint; extract only when the same validation has
  more than one real caller or a stable reusable boundary.

ASP.NET Core Minimal API validation support is evolving. Before adding a global endpoint-filter validation
pipeline, evaluate built-in `AddValidation`, `IProblemDetailsService` integration, request-size metadata, and
file-upload limit guidance against the current target framework.

### Mutating endpoint validation contracts

Validation is assigned by rule ownership rather than inferred from endpoint signatures. The current route inventory
is maintained in [generated endpoint route map](architecture/generated-endpoint-route-map.md).

| Mutation family | Contract shape | Endpoint-only | Domain or application |
| --- | --- | --- | --- |
| Admin body commands | DTO annotations and cross-field rules | Route binding | Result validation from handlers and domain behavior |
| Admin state transitions and delete | None beyond route shape | Route identifiers | Transition and existence checks |
| Admin imports and Catalog image upload | Multipart request shape | File limits, media type, and intake checks | Malware and persistence-backed intake checks |
| Catalog and Branding mutations | Request DTO shape | HTTP problem mapping | Result validation from domain and application services |

Authorization and mutation rate limits remain required execution guards for every management mutation. They do not
replace request validation. Framework parameters, route constraints, and file streaming are intentionally excluded
from reusable request-contract rules because their validation belongs to routing or the endpoint that consumes them.

### Tour Creation

Endpoints dispatch commands through `ISender`; the handler owns the domain call and the save:

```csharp
var result = await sender.Send(new CreateTourCommand(/* values from the DTO */), ct);
if (result.IsFailure)
{
    return result.ToValidationProblem();
}

var tourId = result.Value;
```

### Drafting a payment quote

Payments run as explicit financial operations on the owning tour; each operation has its own command. The
endpoint passes the idempotency key and the revision precondition, and the handler returns a `Result`:

```csharp
var result = await sender.Send(new DraftBookingPaymentQuoteCommand(bookingId, input, actorId, key.Value), ct);
if (result.IsFailure)
{
    return result.ToValidationProblem();
}
```

## Calendar Dates and Current Time

Admin birth dates, tour schedules, and payment dates are civil dates. Use `DateOnly` in domain
values, commands, API contracts, and forms, and PostgreSQL `date` columns. API JSON represents these
values as `yyyy-MM-dd`; clients must stop sending timestamp strings for these fields.
`TourSchedule` owns Admin schedule rules. SharedKernel `DateRange` retains its sub-day semantics.

The current application policy defines the business date as the UTC date. Capture it with
`DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)` at the application or UI boundary.
Pass that one value into age validation and through import analysis and persistence. An import
must not change its age decision when processing crosses midnight. Changing the business timezone
requires an explicit policy change across these boundaries, rather than relying on host-local time.

Use the injected platform `TimeProvider` for booking creation, integration-event occurrence,
idempotency leases, payment recording, and authentication-ticket expiry. Booking creation captures
one UTC instant; lease acquisition and completion capture separate instants. Existing booking and
payment audit columns remain UTC `DateTime` instants. UUIDv7 generation remains at each identity
owner, and authentication keys continue to use cryptographic randomness directly.

The `InitialAdmin` migration creates tour dates and customer birth dates as PostgreSQL `date`
columns, so no timezone conversion applies. Hosted tests prove the dates round-trip.

Management rejects tickets at or after `ExpiresUtc`. Tickets without explicit expiry use the
configured relative cache lifetime. Its explicit expiry checks use the injected clock; cookie
middleware and PostgreSQL cache expiration have their own provider configuration. These tests do
not claim one virtual clock controls the entire authentication pipeline.

References: [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview),
[Npgsql date/time mapping](https://www.npgsql.org/doc/types/datetime.html), and
[PostgreSQL timezone conversion](https://www.postgresql.org/docs/current/functions-datetime.html#FUNCTIONS-DATETIME-ZONECONVERT).

## Related Documentation

Use the [documentation source-of-truth map](README.md#source-of-truth-map) for related repository guidance.
