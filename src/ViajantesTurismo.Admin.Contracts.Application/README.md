# ViajantesTurismo.Admin.Contracts.Application

Data Transfer Objects (DTOs) and application-facing contracts for the Admin API.

## Purpose

Shared request/response contract definitions between API, application, web, and tests. Provides DTOs
with validation attributes for request/response serialization.

## Contents

### DTOs

- **Tour DTOs**: `CreateTourDto`, `UpdateTourDto`, `GetTourDto`, `GetTourPageDto`, `GetTourRetirementDto`
- **Customer DTOs**: `CreateCustomerDto`, `UpdateCustomerDto`, `GetCustomerDto`, `CustomerDetailsDto`, `GetCustomerPageDto`
- **Booking DTOs** (in `Bookings/`): `CreateBookingDto`, `UpdateBookingDetailsDto`, `UpdateBookingDiscountDto`,
  `UpdateBookingNotesDto`, `GetBookingDto`, `GetBookingPageDto`
- **Supporting DTOs**: `AddressDto`, `ContactInfoDto`, `PersonalInfoDto`, `AccommodationPreferencesDto`
- Further folders hold the payment, document, privacy, staff, and operations contracts

### Enumerations

- `BookingStatusDto`, `PaymentStatusDto`, `PaymentMethodDto`, `DiscountTypeDto`, `BedTypeDto`, `BikeTypeDto`, `RoomTypeDto`

### Constants

- **ContractConstants**: Validation constraints (max lengths, price ranges)

## Validation

DTOs include data annotations for:

- Required fields
- String length limits
- Value ranges
- Format validation

## Dependencies

Only the `PandaBear.SharedKernel.BuildingBlocks` package; no project references. Pure application contract definitions for
the API boundary.
