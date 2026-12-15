# ViajantesTurismo.Admin.Application

Application layer providing mapping logic, query interfaces, and application orchestration between domain and
infrastructure layers.

## Purpose

Separates application concerns (mapping, queries, transactions) from pure domain logic. Implements the Application layer
in Clean Architecture, coordinating between domain entities and API/infrastructure layers.

## Components

### Interfaces

- **IQueryService**: Read-only query operations returning DTOs
    - GetTourPage(), GetTourById(), GetActiveTourById(), GetTourRetirement(), SearchTourOptions()
    - GetCustomerPage(), GetCustomerDetailsById(), SearchCustomerOptions()
    - GetBookingPage(), GetBookingById(), GetTourBookingPage(), GetCustomerBookingPage()
    - Optimized for read operations with direct DTO projections

- **IUnitOfWork**: Transaction management interface
    - SaveEntities(CancellationToken) - Commits all changes as a single transaction
    - Implemented by `AdminWriteDbContext` in the Infrastructure layer

The store interfaces such as `ITourStore` and `ICustomerStore` are domain ports. They live in
`ViajantesTurismo.Admin.Domain` (`Tours/ITourStore.cs`, `Customers/ICustomerStore.cs`) and are implemented in
Infrastructure. Their members are `Add`, `GetById`, `GetByBookingId` (tours), `GetByEmail` and `Delete` (customers),
and uniqueness checks such as `IdentifierExists` and `EmailExists`.

### Commands and handlers

Each state change is a command with a handler in a feature folder (`Tours/CreateTour`, `Bookings/ConfirmBooking`,
`Customers/UpdateCustomer`, `Payments`, and so on). Endpoints send the command through the generated mediator.

### Mappers

Static mapper classes for domain and DTO conversions:

- **CustomerMapper**: Customer values and DTOs, including the nested value objects
- **BookingMapper**: Booking enums (`BikeType`, `RoomType`, `BookingStatus`, `PaymentStatus`, `BedType`,
  `DiscountType`) and their DTO counterparts

Other mapping classes in `Mappings/` cover documents, financial records, payment accounts, audit trails, and privacy
requests. Tour and booking read DTOs are projected by `IQueryService`.

## CQRS Pattern

This layer separates **Command Query Responsibility Segregation**:

### Queries (Reads)

- Use **IQueryService** only
- Return DTOs optimized for presentation
- No writes, no business logic
- Used by GET endpoints

### Commands (Writes)

- Run in command handlers that use the domain stores (`ITourStore`, `ICustomerStore`) and `IUnitOfWork`
- Work with full aggregate roots
- Enforce domain business rules
- Used by POST, PUT, PATCH, DELETE endpoints

**Important**: An endpoint reads through `IQueryService` or writes by sending a command, and does not mix the two in
one method.

## Mapping Strategy

Mappers are static classes with static methods to avoid unnecessary instance creation:

```csharp
// Enum mapping
var bikeType = BookingMapper.MapToBikeType(dto.BikeType);
var roomType = BookingMapper.MapToRoomType(dto.RoomType);
```

## Dependencies

- **ViajantesTurismo.Admin.Domain**: Domain entities and business logic
- **ViajantesTurismo.Admin.Contracts.Application**: DTOs and request-validation contracts
- **ViajantesTurismo.Admin.Contracts.IntegrationEvents**: Admin integration-event contracts
- **ViajantesTurismo.Branding.Contracts.IntegrationEvents**: Branding event contracts for the Admin projection

## Architecture Position

```text
┌─────────────────────────────────────┐
│     API Layer (HTTP Endpoints)      │
└─────────────────┬───────────────────┘
                  │
┌─────────────────▼───────────────────┐
│   Application Layer (THIS PROJECT)  │
│   • Commands and handlers          │
│   • Mappers (DTO ↔ Domain)         │
│   • IQueryService (Read ops)       │
│   • IUnitOfWork (Transactions)     │
└─────────┬───────────────┬───────────┘
          │               │
┌─────────▼─────────┐ ┌──▼────────────┐
│  Domain Layer     │ │ Infrastructure│
│  (Business Logic) │ │ (EF Core, DB) │
└───────────────────┘ └───────────────┘
```

## Usage Example

```csharp
// Query operation (GET endpoint)
private static async Task<Ok<GetTourPageDto>> GetTourPage(
    string? page,
    IQueryService queryService,
    CancellationToken ct)
{
    var tours = await queryService.GetTourPage(page, TourPageSort.Default, descending: false, ct);
    return TypedResults.Ok(tours);
}
```

A command endpoint builds the command from the request and sends it with `ISender`. The handler, for example
`CreateTourCommandHandler`, creates the aggregate, adds it to the store, and calls `IUnitOfWork.SaveEntities`.

## Design Principles

- **Single Responsibility**: Each mapper handles one kind of value
- **Stateless**: All methods are static (no instance state)
- **Explicit Conversions**: No implicit casting between domain and DTOs
- **Type Safety**: Enum mappings prevent invalid values
- **Clean Architecture**: Application layer sits between API and Domain/Infrastructure

## See Also

- [Domain Layer README](../ViajantesTurismo.Admin.Domain/README.md)
- [Infrastructure Layer README](../ViajantesTurismo.Admin.Infrastructure/README.md)
- [API Layer README](../ViajantesTurismo.Admin.Api/README.md)
- [Architecture Decisions](../../docs/ARCHITECTURE_DECISIONS.md)
- [Coding Guidelines](../../docs/CODING_GUIDELINES.md)
