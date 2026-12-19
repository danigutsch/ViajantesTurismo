using SharedKernel.BuildingBlocks;
using JetBrains.Annotations;
using ViajantesTurismo.Admin.Domain.Shared;
using SharedKernel.Domain;
using SharedKernel.Results;
using SharedKernel.InputNormalization;

namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>
/// Represents a tour entity with details such as identifier, name, dates, pricing, currency, and included services.
/// </summary>
/// <remarks>
/// <para><strong>AGGREGATE ROOT:</strong> Tour is the aggregate root for the Tour-Booking aggregate.</para>
/// <para>All Booking entities must be created and modified through Tour methods to maintain consistency.</para>
/// <para>Tour enforces business rules and invariants for all bookings within its aggregate boundary.</para>
/// </remarks>
[GenerateModelSupport(Identity = true)]
public sealed partial class Tour : IAggregateRoot<Guid>
{
    private readonly List<Booking> _bookings = [];
    private readonly List<IDomainEvent> _domainEvents = [];
    private string[] _includedServices = [];

    private Tour(
        Guid id,
        string identifier,
        string name,
        TourSchedule schedule,
        TourPricing pricing,
        TourCapacity capacity,
        IEnumerable<string> includedServices)
    {
        Id = id;
        Identifier = identifier;
        Name = name;
        Schedule = schedule;
        Pricing = pricing;
        Capacity = capacity;
        _includedServices = [.. includedServices];

        _domainEvents.Add(new TourCreatedDomainEvent(Id, Identifier, Name));
    }

    /// <summary>
    /// DO NOT USE. This constructor is required by Entity Framework Core for materialisation.
    /// </summary>
    [UsedImplicitly]
    private Tour()
    {
    }

    /// <summary>
    /// Gets the unique tour identifier.
    /// </summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>
    /// Gets the version of the tour, which every stored change of the tour or one of its bookings raises. A payment changes neither.
    /// </summary>
    /// <remarks>The save raises it, so a method of the tour never does.</remarks>
    public long Version { get; private set; } = 1;

    /// <summary>
    /// Gets the unique business identifier for the tour.
    /// </summary>
    public string Identifier { get; private set; } = default!;

    /// <summary>
    /// Gets the name of the tour.
    /// </summary>
    public string Name { get; private set; } = default!;

    /// <summary>
    /// Gets the schedule (date range) for the tour.
    /// </summary>
    public TourSchedule Schedule { get; private set; } = default!;

    /// <summary>
    /// Gets the pricing information for the tour.
    /// </summary>
    public TourPricing Pricing { get; private set; } = default!;

    /// <summary>
    /// Gets the capacity constraints for the tour.
    /// </summary>
    public TourCapacity Capacity { get; private set; } = default!;

    /// <summary>
    /// Gets the array of services included in the tour package (e.g. "Hotel", "Breakfast", "City Tour").
    /// </summary>
    public IReadOnlyList<string> IncludedServices => _includedServices.AsReadOnly();

    /// <summary>
    /// Gets the current count of customers across all confirmed and completed bookings (principals and companions).
    /// </summary>
    public int CurrentCustomerCount =>
        _bookings
            .Where(booking => booking.OccupiesPlaces)
            .Sum(booking => booking.ParticipantCount);

    /// <summary>
    /// Gets the number of available spots remaining.
    /// </summary>
    public int AvailableSpots => Capacity.AvailableSpotsAt(CurrentCustomerCount);

    /// <summary>
    /// Gets whether the tour has reached its minimum capacity.
    /// </summary>
    public bool IsAtMinimumCapacity => Capacity.HasReachedMinimum(CurrentCustomerCount);

    /// <summary>
    /// Gets whether the tour is fully booked (at maximum capacity).
    /// </summary>
    public bool IsFullyBooked => Capacity.IsFullAt(CurrentCustomerCount);

    /// <summary>
    /// Gets the bookings for this tour.
    /// </summary>
    public IReadOnlyList<Booking> Bookings => _bookings.AsReadOnly();

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => _domainEvents.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>
    /// Creates a new instance of the <see cref="Tour"/> class with validation.
    /// </summary>
    /// <param name="id">The tour identifier chosen by the caller.</param>
    /// <param name="definition">The values used to create the tour.</param>
    /// <returns>A Result containing the Tour if validation succeeds, or an error if validation fails.</returns>
    public static Result<Tour> Create(Guid id, TourDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var identifier = StringSanitizer.Sanitize(definition.Identifier);
        var name = StringSanitizer.Sanitize(definition.Name);
        var sanitizedServices = StringSanitizer.SanitizeCollection(definition.IncludedServices);

        var errors = new ValidationErrors();
        if (id == Guid.Empty)
        {
            errors.Add(TourErrors.InvalidTourId());
        }

        AddDetailsErrors(errors, identifier, name);

        var scheduleResult = TourSchedule.Create(definition.Schedule.StartDate, definition.Schedule.EndDate);
        if (scheduleResult.IsFailure)
        {
            errors.Add(scheduleResult);
        }
        else if (scheduleResult.Value.DurationDays < AdminDomainLimits.MinimumTourDurationDays)
        {
            errors.Add(TourErrors.DurationTooShort(AdminDomainLimits.MinimumTourDurationDays,
                scheduleResult.Value.DurationDays));
        }

        var pricingResult = TourPricing.Create(
            definition.Pricing.BasePrice,
            definition.Pricing.SingleRoomSupplementPrice,
            definition.Pricing.RegularBikePrice,
            definition.Pricing.EBikePrice,
            definition.Pricing.Currency);
        if (pricingResult.IsFailure)
        {
            errors.Add(pricingResult);
        }

        var capacityResult = TourCapacity.Create(definition.Capacity.MinCustomers, definition.Capacity.MaxCustomers);
        if (capacityResult.IsFailure)
        {
            errors.Add(capacityResult);
        }

        if (errors.HasErrors)
        {
            return errors.ToResult<Tour>();
        }

        return Result.Ok(new Tour(
            id,
            identifier,
            name,
            scheduleResult.Value,
            pricingResult.Value,
            capacityResult.Value,
            sanitizedServices));
    }

    /// <summary>
    /// Revises every editable tour value at once: details, schedule, pricing, capacity, and included services.
    /// </summary>
    /// <remarks>
    /// All values are validated before any change is applied, so a failure leaves the tour unchanged and
    /// reports every invalid value. The identifier and currency cannot change while bookings exist, and
    /// the maximum capacity cannot drop below the current customer count.
    /// </remarks>
    /// <param name="definition">The revised tour values.</param>
    /// <returns>A Result indicating success or every validation failure.</returns>
    public Result Revise(TourDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (IsRetired)
        {
            return TourErrors.TourIsRetired();
        }

        var identifier = StringSanitizer.Sanitize(definition.Identifier);
        var name = StringSanitizer.Sanitize(definition.Name);

        if (_bookings.Count > 0 && !string.Equals(Identifier, identifier, StringComparison.Ordinal))
        {
            return TourErrors.IdentifierCannotBeChangedWithBookings();
        }

        if (_bookings.Count > 0 && definition.Pricing.Currency != Pricing.Currency)
        {
            return TourErrors.CurrencyCannotBeChangedWithBookings();
        }

        var errors = new ValidationErrors();
        AddDetailsErrors(errors, identifier, name);

        var scheduleResult = TourSchedule.Create(definition.Schedule.StartDate, definition.Schedule.EndDate);
        if (scheduleResult.IsFailure)
        {
            errors.Add(scheduleResult);
        }
        else if (scheduleResult.Value.DurationDays < AdminDomainLimits.MinimumTourDurationDays)
        {
            errors.Add(TourErrors.DurationTooShort(AdminDomainLimits.MinimumTourDurationDays,
                scheduleResult.Value.DurationDays));
        }

        var pricingResult = TourPricing.Create(
            definition.Pricing.BasePrice,
            definition.Pricing.SingleRoomSupplementPrice,
            definition.Pricing.RegularBikePrice,
            definition.Pricing.EBikePrice,
            definition.Pricing.Currency);
        if (pricingResult.IsFailure)
        {
            errors.Add(pricingResult);
        }

        var capacityResult = TourCapacity.Create(definition.Capacity.MinCustomers, definition.Capacity.MaxCustomers);
        if (capacityResult.IsFailure)
        {
            errors.Add(capacityResult);
        }
        else if (definition.Capacity.MaxCustomers < CurrentCustomerCount)
        {
            errors.Add(TourErrors.CannotReduceCapacityBelowCurrentBookings(definition.Capacity.MaxCustomers,
                CurrentCustomerCount));
        }

        if (errors.HasErrors)
        {
            return errors.ToResult();
        }

        Identifier = identifier;
        Name = name;
        Schedule = scheduleResult.Value;
        Pricing = pricingResult.Value;
        Capacity = capacityResult.Value;
        _includedServices = StringSanitizer.SanitizeCollection(definition.IncludedServices);
        return Result.Ok();
    }

    /// <summary>
    /// Updates the tour's basic information (identifier and name).
    /// </summary>
    /// <remarks>
    /// Cannot update tour identifier if bookings exist.
    /// </remarks>
    /// <param name="identifier">The unique business identifier for the tour.</param>
    /// <param name="name">The descriptive name of the tour.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdateDetails(string identifier, string name)
    {
        var sanitizedIdentifier = StringSanitizer.Sanitize(identifier);

        if (_bookings.Count > 0 && !string.Equals(Identifier, sanitizedIdentifier, StringComparison.Ordinal))
        {
            return TourErrors.IdentifierCannotBeChangedWithBookings();
        }

        var sanitizedName = StringSanitizer.Sanitize(name);

        var errors = new ValidationErrors();
        AddDetailsErrors(errors, sanitizedIdentifier, sanitizedName);

        if (errors.HasErrors)
        {
            return errors.ToResult();
        }

        Identifier = sanitizedIdentifier;
        Name = sanitizedName;
        return Result.Ok();
    }

    /// <summary>
    /// Updates the tour's schedule (start and end dates).
    /// </summary>
    /// <param name="startDate">The start date of the tour.</param>
    /// <param name="endDate">The end date of the tour.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdateSchedule(DateOnly startDate, DateOnly endDate)
    {
        var scheduleResult = TourSchedule.Create(startDate, endDate);
        if (scheduleResult.IsFailure)
        {
            return scheduleResult.ConvertError();
        }

        if (scheduleResult.Value.DurationDays < AdminDomainLimits.MinimumTourDurationDays)
        {
            return TourErrors.DurationTooShort(AdminDomainLimits.MinimumTourDurationDays,
                scheduleResult.Value.DurationDays);
        }

        Schedule = scheduleResult.Value;
        return Result.Ok();
    }

    /// <summary>
    /// Updates all pricing for the tour except for base price but including supplements, and bike rentals.
    /// </summary>
    /// <param name="singleRoomSupplementPrice">The supplement price for single room occupancy.</param>
    /// <param name="regularBikePrice">The price for renting a regular bike.</param>
    /// <param name="eBikePrice">The price for renting an e-bike.</param>
    /// <param name="currency">The currency for all prices.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdatePricing(
        decimal singleRoomSupplementPrice,
        decimal regularBikePrice,
        decimal eBikePrice,
        Currency currency)
    {
        if (currency != Pricing.Currency && _bookings.Count > 0)
        {
            return TourErrors.CurrencyCannotBeChangedWithBookings();
        }

        var pricingResult = TourPricing.Create(
            Pricing.BasePrice,
            singleRoomSupplementPrice,
            regularBikePrice,
            eBikePrice,
            currency);

        if (pricingResult.IsFailure)
        {
            return pricingResult.ConvertError();
        }

        Pricing = pricingResult.Value;
        return Result.Ok();
    }

    /// <summary>
    /// Updates the base price of the tour.
    /// </summary>
    /// <remarks>
    /// Base price changes do not affect existing bookings as they capture a price snapshot at creation.
    /// </remarks>
    /// <param name="price">The new base price per person.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdateBasePrice(decimal price)
    {
        var pricingResult = TourPricing.Create(
            price,
            Pricing.SingleRoomSupplementPrice,
            Pricing.RegularBikePrice,
            Pricing.EBikePrice,
            Pricing.Currency);

        if (pricingResult.IsFailure)
        {
            return pricingResult.ConvertError();
        }

        Pricing = pricingResult.Value;
        return Result.Ok();
    }

    /// <remarks>
    /// Cannot update tour currency if bookings exist.
    /// </remarks>
    /// <param name="currency">The new currency.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdateCurrency(Currency currency)
    {
        if (_bookings.Count > 0)
        {
            return TourErrors.CurrencyCannotBeChangedWithBookings();
        }

        var pricingResult = TourPricing.Create(
            Pricing.BasePrice,
            Pricing.SingleRoomSupplementPrice,
            Pricing.RegularBikePrice,
            Pricing.EBikePrice,
            currency);

        if (pricingResult.IsFailure)
        {
            return pricingResult.ConvertError();
        }

        Pricing = pricingResult.Value;
        return Result.Ok();
    }

    /// <summary>
    /// Updates the services included in the tour package.
    /// </summary>
    /// <param name="includedServices">The collection of services included in the tour package.</param>
    public void UpdateIncludedServices(IEnumerable<string> includedServices)
    {
        var sanitizedServices = StringSanitizer.SanitizeCollection(includedServices);

        _includedServices = sanitizedServices;
    }

    /// <summary>
    /// Updates the minimum and maximum customer capacity for the tour.
    /// </summary>
    /// <param name="minCustomers">The minimum number of customers required.</param>
    /// <param name="maxCustomers">The maximum number of customers allowed.</param>
    /// <returns>A Result indicating success or failure.</returns>
    public Result UpdateCapacity(int minCustomers, int maxCustomers)
    {
        var capacityResult = TourCapacity.Create(minCustomers, maxCustomers);
        if (capacityResult.IsFailure)
        {
            return capacityResult.ConvertError();
        }

        if (maxCustomers < CurrentCustomerCount)
        {
            return TourErrors.CannotReduceCapacityBelowCurrentBookings(maxCustomers, CurrentCustomerCount);
        }

        Capacity = capacityResult.Value;
        return Result.Ok();
    }

    /// <summary>
    /// Adds a new booking to this tour.
    /// Validates that BikeType.None is not used per US-11 requirement (None is a placeholder value, not a valid booking choice).
    /// </summary>
    /// <param name="bookingId">The booking identifier chosen by the caller.</param>
    /// <param name="request">The booking details to validate and add.</param>
    /// <param name="createdAt">The captured UTC booking creation instant.</param>
    /// <returns>A Result containing the created booking if successful, or validation errors.</returns>
    public Result<Booking> AddBooking(Guid bookingId, TourBookingRequest request, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(request);

        var acceptance = EnsureAcceptsBooking(bookingId);
        if (acceptance.IsFailure)
        {
            return acceptance.ConvertError<Booking>();
        }

        var choices = ValidateBookingChoices(request);
        if (choices.IsFailure)
        {
            return choices.ConvertError<Booking>();
        }

        var principalBikePrice = GetBikePrice(request.Travelers.PrincipalBikeType);
        var principalCustomerResult =
            BookingCustomer.Create(request.Travelers.PrincipalCustomerId, request.Travelers.PrincipalBikeType, principalBikePrice);
        if (principalCustomerResult.IsFailure)
        {
            return principalCustomerResult.ConvertError<BookingCustomer, Booking>();
        }

        var companionCustomerResult = CreateCompanionCustomer(request.Travelers.CompanionCustomerId, request.Travelers.CompanionBikeType);
        if (companionCustomerResult is { IsFailure: true })
        {
            return companionCustomerResult.Value.ConvertError<BookingCustomer, Booking>();
        }

        var companionCustomer = companionCustomerResult?.Value;

        var roomAdditionalCost = CalculateRoomAdditionalCost(request.RoomType);

        var discountResult = Discount.Create(request.Discount.Type, request.Discount.Amount, request.Discount.Reason);
        if (discountResult.IsFailure)
        {
            return discountResult.ConvertError<Discount, Booking>();
        }

        var result = Booking.Create(
            new BookingRegistration(bookingId, Id, createdAt),
            Pricing.BasePrice,
            new BookingRoom(request.RoomType, roomAdditionalCost),
            principalCustomerResult.Value,
            companionCustomer,
            discountResult.Value,
            request.Notes);

        if (result.IsSuccess)
        {
            _bookings.Add(result.Value);
        }

        return result;
    }

    private Result EnsureAcceptsBooking(Guid bookingId)
    {
        if (FindBooking(bookingId).HasValue)
        {
            return CreationResults.AlreadyCreated();
        }

        if (IsRetired)
        {
            return TourErrors.TourIsRetired();
        }

        return IsFullyBooked
            ? TourErrors.TourFullyBooked(Capacity.MaxCustomers, CurrentCustomerCount)
            : Result.Ok();
    }

    private static Result ValidateBookingChoices(TourBookingRequest request)
    {
        var principalValidation = ValidatePrincipalBikeType(request.Travelers.PrincipalBikeType);
        if (principalValidation.IsFailure)
        {
            return principalValidation;
        }

        var companionValidation = ValidateCompanionBikeType(request.Travelers.CompanionCustomerId, request.Travelers.CompanionBikeType);
        if (companionValidation.IsFailure)
        {
            return companionValidation;
        }

        if (!Enum.IsDefined(request.RoomType))
        {
            return BookingErrors.InvalidRoomType(request.RoomType);
        }

        return request is { RoomType: RoomType.SingleOccupancy, Travelers.CompanionCustomerId: not null }
            ? BookingErrors.SingleRoomCannotHaveCompanion()
            : Result.Ok();
    }

    private static Result ValidatePrincipalBikeType(BikeType principalBikeType)
    {
        if (!Enum.IsDefined(principalBikeType))
        {
            return BookingErrors.InvalidBikeType(principalBikeType);
        }

        if (principalBikeType == BikeType.None)
        {
            return BookingErrors.BikeTypeNotSelected();
        }

        return Result.Ok();
    }

    private static Result ValidateCompanionBikeType(Guid? companionCustomerId, BikeType? companionBikeType)
    {
        if (!companionCustomerId.HasValue)
        {
            return Result.Ok();
        }

        if (companionBikeType is null or BikeType.None)
        {
            return BookingErrors.BikeTypeNotSelected();
        }

        if (!Enum.IsDefined(companionBikeType.Value))
        {
            return BookingErrors.InvalidBikeType(companionBikeType.Value);
        }

        return Result.Ok();
    }

    private static Result ValidateUpdatedSelections(RoomType roomType, BikeType principalBikeType, BikeType? companionBikeType)
    {
        if (!Enum.IsDefined(roomType))
        {
            return BookingErrors.InvalidRoomType(roomType);
        }

        if (!Enum.IsDefined(principalBikeType))
        {
            return BookingErrors.InvalidBikeType(principalBikeType);
        }

        if (companionBikeType.HasValue && !Enum.IsDefined(companionBikeType.Value))
        {
            return BookingErrors.InvalidBikeType(companionBikeType.Value);
        }

        return principalBikeType == BikeType.None || companionBikeType == BikeType.None
            ? BookingErrors.BikeTypeNotSelected()
            : Result.Ok();
    }

    private decimal GetBikePrice(BikeType bikeType) => bikeType switch
    {
        BikeType.Regular => Pricing.RegularBikePrice,
        BikeType.EBike => Pricing.EBikePrice,
        _ => throw new ArgumentOutOfRangeException(nameof(bikeType), bikeType, $"Invalid bike type: {bikeType}")
    };

    private Result<BookingCustomer>? CreateCompanionCustomer(Guid? companionCustomerId, BikeType? companionBikeType)
    {
        if (companionCustomerId is null)
        {
            return null;
        }

        var bikeType = companionBikeType ?? BikeType.None;
        var bikePrice = GetBikePrice(bikeType);
        return BookingCustomer.Create(companionCustomerId.Value, bikeType, bikePrice);
    }

    private decimal CalculateRoomAdditionalCost(RoomType roomType) => roomType switch
    {
        RoomType.DoubleOccupancy => 0m,
        RoomType.SingleOccupancy => Pricing.SingleRoomSupplementPrice,
        _ => throw new ArgumentOutOfRangeException(nameof(roomType), roomType, $"Invalid room type: {roomType}")
    };

    /// <summary>
    /// Cancels a booking.
    /// </summary>
    /// <param name="bookingId">The ID of the booking to cancel.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result CancelBooking(Guid bookingId)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        return bookingResult.Value.Cancel();
    }

    /// <summary>
    /// Confirms a booking.
    /// </summary>
    /// <param name="bookingId">The ID of the booking to confirm.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result ConfirmBooking(Guid bookingId)
    {
        if (IsRetired)
        {
            return TourErrors.TourIsRetired();
        }

        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        var booking = bookingResult.Value;
        if (booking.Status == BookingStatus.Pending)
        {
            var proposedCount = CurrentCustomerCount + booking.ParticipantCount;
            if (proposedCount > Capacity.MaxCustomers)
            {
                return TourErrors.ConfirmedCapacityExceeded(
                    Capacity.MaxCustomers,
                    CurrentCustomerCount,
                    proposedCount);
            }
        }

        return booking.Confirm();
    }

    /// <summary>
    /// Completes a booking.
    /// </summary>
    /// <param name="bookingId">The ID of the booking to complete.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result CompleteBooking(Guid bookingId)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        return bookingResult.Value.Complete();
    }

    /// <summary>
    /// Updates the notes of a booking.
    /// </summary>
    /// <param name="bookingId">The ID of the booking to update.</param>
    /// <param name="notes">The updated notes.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result UpdateBookingNotes(Guid bookingId, string? notes)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        return bookingResult.IsFailure
            ? bookingResult.ConvertError()
            : bookingResult.Value.UpdateNotes(notes);
    }

    /// <summary>
    /// Clears the staff free text of a booking, its notes and the reason of its discount, in any booking status. Prices are unchanged.
    /// </summary>
    /// <param name="bookingId">The ID of the booking.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result EraseBookingStaffText(Guid bookingId)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        bookingResult.Value.EraseStaffText();
        return Result.Ok();
    }

    /// <summary>
    /// Updates the discount of a booking.
    /// </summary>
    /// <param name="bookingId">The ID of the booking to update.</param>
    /// <param name="discountType">The discount type.</param>
    /// <param name="discountAmount">The discount amount.</param>
    /// <param name="discountReason">The discount reason.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result UpdateBookingDiscount(
        Guid bookingId,
        DiscountType discountType,
        decimal discountAmount,
        string? discountReason)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        var discountResult = Discount.Create(discountType, discountAmount, discountReason);
        if (discountResult.IsFailure)
        {
            return discountResult.ConvertError();
        }

        return bookingResult.Value.UpdateDiscount(discountResult.Value);
    }

    /// <summary>
    /// Gets the customers who travel on a booking, which a document generated for the booking records: the principal
    /// traveler, then the companion when present.
    /// </summary>
    /// <param name="bookingId">The booking.</param>
    /// <returns>One or two customer identifiers, or none when the tour has no such booking.</returns>
    public IReadOnlyList<Guid> GetBookingTravelerCustomerIds(Guid bookingId) =>
        _bookings.FirstOrDefault(booking => booking.Id == bookingId) switch
        {
            null => [],
            { CompanionCustomer: null } booking => [booking.PrincipalCustomer.CustomerId],
            { CompanionCustomer: { } companion } booking => [booking.PrincipalCustomer.CustomerId, companion.CustomerId],
        };

    /// <summary>
    /// Gets whether updating the booking with the given companion would change who travels on it, so the caller knows
    /// to check the booking's documents for a disposition hold first.
    /// </summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="companionCustomerId">The proposed companion, or <see langword="null" /> for none.</param>
    /// <returns><see langword="true" /> when the companion would be added, replaced or removed.</returns>
    public bool ChangesBookingTravelers(Guid bookingId, Guid? companionCustomerId) =>
        _bookings.FirstOrDefault(booking => booking.Id == bookingId)?.ChangesCompanion(companionCustomerId) ?? false;

    /// <summary>
    /// Updates the details of a booking (room type, bikes, companion).
    /// </summary>
    /// <param name="bookingId">The ID of the booking to update.</param>
    /// <param name="roomType">The new room type.</param>
    /// <param name="principalBikeType">The new bike type for the principal customer.</param>
    /// <param name="companionCustomerId">The companion customer ID (null to remove the companion).</param>
    /// <param name="companionBikeType">The bike type for the companion (required if a companion present).</param>
    /// <param name="documentsUnderHold">
    /// Whether a disposition hold restrains a document generated for the booking. A held document keeps the booking's
    /// travelers as they are, so the update is refused when it would add, replace or remove the companion.
    /// </param>
    /// <returns>A result indicating success or failure.</returns>
    public Result UpdateBookingDetails(
        Guid bookingId,
        RoomType roomType,
        BikeType principalBikeType,
        Guid? companionCustomerId,
        BikeType? companionBikeType,
        bool documentsUnderHold = false)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        var booking = bookingResult.Value;

        var selections = ValidateUpdatedSelections(roomType, principalBikeType, companionBikeType);
        if (selections.IsFailure)
        {
            return selections;
        }

        if (documentsUnderHold && booking.ChangesCompanion(companionCustomerId))
        {
            return BookingErrors.TravelersUnderDocumentHold();
        }

        // WHY: Only a changed item takes the current tour price; the others keep the price they were sold at.
        var principalBikePrice = principalBikeType == booking.PrincipalCustomer.BikeType
            ? booking.PrincipalCustomer.BikePrice
            : GetBikePrice(principalBikeType);

        var companionCustomerResult = ValidateAndCreateCompanionForUpdate(
            booking,
            companionCustomerId,
            companionBikeType);

        if (companionCustomerResult.IsFailure)
        {
            return companionCustomerResult.ConvertError();
        }

        var roomAdditionalCost = roomType == booking.RoomType ? booking.RoomAdditionalCost : CalculateRoomAdditionalCost(roomType);

        var companionOption = companionCustomerResult.Value;
        var companionCustomer = companionOption.HasValue ? companionOption.Value : null;

        var occupancy = ValidateUpdatedOccupancy(booking, roomType, companionCustomer);
        if (occupancy.IsFailure)
        {
            return occupancy;
        }

        var principalCustomerResult = BookingCustomer.Create(booking.PrincipalCustomer.CustomerId, principalBikeType, principalBikePrice);
        return principalCustomerResult.IsFailure
            ? principalCustomerResult.ConvertError()
            : booking.UpdateServices(new BookingRoom(roomType, roomAdditionalCost), principalCustomerResult.Value, companionCustomer);
    }

    private Result ValidateUpdatedOccupancy(Booking booking, RoomType roomType, BookingCustomer? companionCustomer)
    {
        if (roomType == RoomType.SingleOccupancy && companionCustomer is not null)
        {
            return BookingErrors.SingleRoomCannotHaveCompanion();
        }

        var proposedParticipantCount = companionCustomer is null ? 1 : 2;
        var proposedCount = CurrentCustomerCount - booking.ParticipantCount + proposedParticipantCount;

        return booking.OccupiesPlaces && proposedCount > Capacity.MaxCustomers
            ? TourErrors.ConfirmedCapacityExceeded(Capacity.MaxCustomers, CurrentCustomerCount, proposedCount)
            : Result.Ok();
    }

    private Result<Option<BookingCustomer>> ValidateAndCreateCompanionForUpdate(
        Booking booking,
        Guid? companionCustomerId,
        BikeType? companionBikeType)
    {
        if (!companionCustomerId.HasValue && companionBikeType.HasValue)
        {
            return BookingErrors.CompanionBikeWithoutCompanion().ConvertError<Option<BookingCustomer>>();
        }

        if (!companionCustomerId.HasValue)
        {
            return Result.Ok(Option.None<BookingCustomer>());
        }

        if (!companionBikeType.HasValue)
        {
            return BookingErrors.CompanionBikeTypeRequired().ConvertError<Option<BookingCustomer>>();
        }

        if (booking.PrincipalCustomer.CustomerId == companionCustomerId.Value)
        {
            return TourErrors.PrincipalAndCompanionCannotBeSame().ConvertError<Option<BookingCustomer>>();
        }

        var companionBikePrice = booking.CompanionCustomer is { } sold && sold.CustomerId == companionCustomerId.Value && sold.BikeType == companionBikeType.Value
            ? sold.BikePrice
            : GetBikePrice(companionBikeType.Value);
        var companionCustomerResult = BookingCustomer.Create(
            companionCustomerId.Value,
            companionBikeType.Value,
            companionBikePrice);

        if (companionCustomerResult.IsFailure)
        {
            return companionCustomerResult.ConvertError<BookingCustomer, Option<BookingCustomer>>();
        }

        return Result.Ok(Option.Some(companionCustomerResult.Value));
    }

    /// <summary>
    /// Removes a booking from this tour.
    /// Only pending bookings can be removed (INV-TOUR-019).
    /// </summary>
    /// <param name="bookingId">The ID of the booking to remove.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result RemoveBooking(Guid bookingId)
    {
        var bookingResult = FindBooking(bookingId).ToNotFoundResult(bookingId, "this tour");
        if (bookingResult.IsFailure)
        {
            return bookingResult.ConvertError();
        }

        var booking = bookingResult.Value;

        if (booking.HasFinancialHistory)
        {
            return Payments.FinancialErrors.Unavailable();
        }

        if (!booking.IsPending)
        {
            return TourErrors.CannotRemoveNonPendingBooking(booking.Status);
        }

        _bookings.Remove(booking);
        return Result.Ok();
    }

    private Option<Booking> FindBooking(Guid bookingId) =>
        Option.FromNullable(_bookings.FirstOrDefault(booking => booking.Id == bookingId));

    private static void AddDetailsErrors(ValidationErrors errors, string identifier, string name)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            errors.Add(TourErrors.EmptyIdentifier());
        }
        else if (identifier.Length > AdminDomainLimits.MaxDefaultLength)
        {
            errors.Add(TourErrors.IdentifierTooLong(AdminDomainLimits.MaxDefaultLength, identifier.Length));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(TourErrors.EmptyName());
        }
        else if (name.Length > AdminDomainLimits.MaxNameLength)
        {
            errors.Add(TourErrors.NameTooLong(AdminDomainLimits.MaxNameLength, name.Length));
        }
    }
}
