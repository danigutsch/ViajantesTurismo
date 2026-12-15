# ViajantesTurismo.Admin.Domain

Core business logic for tours, bookings, and customers with domain rule enforcement.

## Aggregates

### Tour (Aggregate Root)

Manages tour definitions (dates, pricing, services) and owns all Booking operations.

**Operations**: `Create`, `Revise`, `UpdateDetails`, `UpdateSchedule`, `UpdatePricing`, `UpdateBasePrice`, `UpdateCurrency`,
`UpdateCapacity`, `UpdateIncludedServices`, `Retire`, `RecordCatalogRetirement`,
`AddBooking`, `ConfirmBooking`, `CancelBooking`, `CompleteBooking`, `RemoveBooking`,
`UpdateBookingNotes`, `UpdateBookingDiscount`, `UpdateBookingDetails`, `EraseBookingStaffText`.
The booking financial workflow (`DraftBookingPaymentSchedule`, `RecordBookingReceipt`, `AllocateBookingPayment`,
`DraftBookingPaymentRefund` and the related approve, reverse, and review operations) also goes through `Tour`.

### Customer (Aggregate Root)

Customer profiles with personal, contact, medical, and accommodation information.

**Operations**: `Create`, `Revise` (replaces all details from a `CustomerDefinition`), `Anonymize`, `CheckBookable`

### Booking (Entity, internal)

Bookings are **owned by Tour** — all modifications go through Tour methods. Direct access is blocked by `internal`
modifiers.

```csharp
// ✅ Through aggregate root
tour.AddBooking(customerId, bikeType, ...);
tour.ConfirmBooking(bookingId);

// ❌ Direct modification blocked
```

**State machine:**

```text
Pending → Confirmed → Completed
   ↓          ↓
Cancelled ←───┘
(terminal: Cancelled, Completed)
```

## Patterns

- **Result pattern**: All operations return `Result<T>` / `Result` — no exceptions for business rules.
- **Factory methods**: Static `Create(...)` methods enforce valid state from construction.
- **Calculated properties**: `Subtotal`, `TotalPrice`, `AmountPaid`, `RemainingBalance` — always derived, never stored. The last
  two come from the booking's financial history.
- **Dedicated error classes**: `BookingErrors`, `TourErrors`, `CustomerErrors` with typed factory methods.

## Pricing Model

`TotalPrice = (BasePrice + RoomSupplement + Bike1 + Bike2) − Discount`

- Base price is for double occupancy (not per person).
- Single room adds the supplement.
- Bikes are per-person charges.

## Dependencies

- **SharedKernel.Results** — Result pattern and option primitives
- **SharedKernel.BuildingBlocks** — Base value-object types, `Currency`, and shared value objects
- **SharedKernel.InputNormalization** — Shared input normalization helpers
- **SharedKernel.AuditTrail**, **SharedKernel.DocumentRendering**, **SharedKernel.DocumentWorkflow**, and
  **SharedKernel.Domain** — audit, travel-document, and domain-event building blocks
- Domain-owned limits in `AdminDomainLimits` — validation and persistence constraints

## See Also

- [Domain Validation](../../docs/DOMAIN_VALIDATION.md) — Complete business rules reference
- [Aggregates](../../docs/domain/AGGREGATES.md) — Invariants and design rationale
- [Glossary](../../docs/domain/GLOSSARY.md) — Enums, value objects, terminology
- [Architecture Decisions](../../docs/ARCHITECTURE_DECISIONS.md)
