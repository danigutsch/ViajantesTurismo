# ADR-039: Generated Messaging Dispatch Ownership

**Status**: Accepted - 2026-07-19

## Context

Mediator, domain-event, and integration-event dispatch all bind closed generic types that are known at compile
time. Runtime adapters, registration objects, dictionaries, and service-provider lookup would duplicate dispatch
ownership and let composition order decide which `IDomainEventDispatcher` implementation wins. Domain and
integration events stay separate, as [Events and Messaging](../domain/EVENTS_AND_MESSAGING.md) describes.

A bounded comparison of Mediator 3.0.2, Immediate.Handlers 3.11.1, Foundatio.Mediator 1.3.3, and
FastEndpoints showed that direct generated methods and exhaustive cases keep consumer glue smaller and
more explicit than runtime type recovery. The research supports generation of mechanical binding, not
adoption of another mediator framework or generation of business logic.

## Decision

- The mediator generator emits typed request, stream, notification, handler, and pipeline paths.
  Generic sender and publisher APIs remain for real interface-typed and object-dispatch callers, and
  forward through exhaustive generated cases.
- `AppMediator` receives closed typed `Func<T>` handler and pipeline dependencies. The factories defer
  scoped resolution until dispatch, avoiding constructor cycles without a general runtime registry.
- Domain-event provider generators emit closed `IDomainEventDispatchHandler` implementations. The
  scoped `CompositeDomainEventDispatcher` composes outbox and audit handlers without registration-order
  ownership of `IDomainEventDispatcher`. These APIs belong to `SharedKernel.Domain`; the EF integration
  belongs to `SharedKernel.Domain.EntityFrameworkCore`.
- Each host supplies explicit `JsonTypeInfo<T>` metadata. Generated serializers and envelope publishers
  use closed typed cases instead of contract registration objects or dictionaries.
- Background consumers retain the genuine scope boundaries. One consumer scope owns each claimed
  batch and its generated publisher. Each envelope delivery creates and asynchronously disposes a child
  scope, then resolves the closed `IIntegrationEventHandler<T>` from that scope. The transport consumer
  passes the batch's messages to the publisher sequentially and forwards cancellation without
  generating business logic.
- Outbox and inbox registration remain separate. Producer contexts do not acquire inbox schema or
  idempotency services implicitly.
- Generated delivery resolves the closed `IIntegrationEventHandler<T>` interface, not the concrete handler type.
  Catalog composes idempotency as a decorator on that interface, so resolving the concrete type would skip
  duplicate-delivery protection.

## Consequences

- Missing and duplicate integration-event consumer handlers fail compilation with `SKMSG001` and
  `SKMSG002`; duplicate consumer event types fail compilation with `SKMSG003`; invalid registered
  contract types fail compilation with `SKMSG006`.
- The generated publisher constructor holds the scope factory and closed JSON metadata, not scoped
  handlers. Closed handler registrations remain visible to DI validation and are resolved only inside
  an envelope's asynchronously disposed child scope.
- Adding a contract requires explicit metadata and generated host composition.
- Dynamic runtime registries are not retained without a demonstrated dynamic caller.
- The repository owns the generators and their diagnostics instead of a third-party mediator.

## Alternatives Considered

- **Adopt a third-party mediator or endpoint framework.** Mediator 3.0.2, Immediate.Handlers 3.11.1,
  Foundatio.Mediator 1.3.3, and FastEndpoints were compared. Not chosen: direct generated methods with exhaustive
  cases keep consumer glue smaller and more explicit than runtime type recovery, and the research supports
  generating mechanical binding, not adopting another framework or generating business logic.
- **Keep runtime registries and service-provider lookup.** Rejected: the closed generic types are known at compile
  time, and composition order would decide which `IDomainEventDispatcher` wins.

## Links

- [Back to ADR Index](../ARCHITECTURE_DECISIONS.md)
- [Events and Messaging](../domain/EVENTS_AND_MESSAGING.md)
- [SharedKernel consumption](../SHAREDKERNEL_CONSUMPTION.md)
