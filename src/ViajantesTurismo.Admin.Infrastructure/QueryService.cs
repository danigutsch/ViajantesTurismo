using ViajantesTurismo.Admin.Application.Bookings;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Read-side query service backed by the Admin read database context.</summary>
/// <param name="dbContext">The Admin read database context.</param>
/// <param name="histories">Payment history store used to attach booking financial state.</param>
internal sealed class QueryService(AdminReadDbContext dbContext, PaymentHistoryStore histories) : IQueryService, IDocumentSourceQuery
{
    /// <inheritdoc />
    public async Task<GetTourPageDto> GetTourPage(string? page, TourPageSort sort, bool descending, CancellationToken ct)
    {
        var tours = dbContext.Tours.Where(tour => tour.RetirementId == null);
        var total = await tours.CountAsync(ct);
        var window = PageWindow.Create(page, ContractConstants.TourListPageSize, total);
        var summaries = tours.Select(tour => new
        {
            tour.Id,
            tour.Identifier,
            tour.Name,
            tour.Schedule.StartDate,
            tour.Schedule.EndDate,
            tour.Pricing.BasePrice,
            tour.Pricing.SingleRoomSupplementPrice,
            tour.Pricing.RegularBikePrice,
            tour.Pricing.EBikePrice,
            tour.Pricing.Currency,
            tour.Capacity,
            // WHY: Match Tour.CurrentCustomerCount when counting travelers in SQL.
            CurrentCustomerCount = tour.Bookings.Where(booking => booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed)
                .Sum(booking => booking.CompanionCustomer == null ? 1 : 2)
        });
        var ordered = sort switch
        {
            TourPageSort.Identifier => OrderBy(summaries, tour => tour.Identifier, descending),
            TourPageSort.Name => OrderBy(summaries, tour => tour.Name, descending),
            TourPageSort.StartDate => OrderBy(summaries, tour => tour.StartDate, descending),
            TourPageSort.EndDate => OrderBy(summaries, tour => tour.EndDate, descending),
            TourPageSort.Price => OrderBy(summaries, tour => tour.BasePrice, descending),
            TourPageSort.CurrentCustomerCount => OrderBy(summaries, tour => tour.CurrentCustomerCount, descending),
            _ => summaries.OrderByDescending(tour => tour.Id)
        };
        if (sort != TourPageSort.Default)
        {
            ordered = ordered.ThenByDescending(tour => tour.Id);
        }

        var rows = await ordered.Skip(window.Skip).Take(window.Take).ToArrayAsync(ct);
        var items = rows.Select(row => new GetTourListItemDto(row.Id, row.Identifier, row.Name, row.StartDate, row.EndDate,
            row.BasePrice, row.SingleRoomSupplementPrice, row.RegularBikePrice, row.EBikePrice, row.Currency.Code,
            row.Capacity.MinCustomers, row.Capacity.MaxCustomers, row.CurrentCustomerCount,
            row.Capacity.AvailableSpotsAt(row.CurrentCustomerCount), row.Capacity.IsFullAt(row.CurrentCustomerCount),
            row.Capacity.HasReachedMinimum(row.CurrentCustomerCount))).ToArray();
        return new GetTourPageDto(items, Math.Max(total, items.Length));
    }

    /// <inheritdoc />
    public async Task<GetTourOptionsDto> SearchTourOptions(TourOptionSearchDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tours = dbContext.Tours.Where(tour => tour.RetirementId == null);
        var key = SearchKey.Of(request.Query);
        if (key.Length > 0)
        {
            var pattern = SqlLikePattern.ContainsLiteral(key);
            tours = tours.Where(tour =>
                EF.Functions.ILike(EF.Functions.Unaccent(tour.Name), EF.Functions.Unaccent(pattern), SqlLikePattern.EscapeCharacter) ||
                EF.Functions.ILike(EF.Functions.Unaccent(tour.Identifier), EF.Functions.Unaccent(pattern), SqlLikePattern.EscapeCharacter));
        }

        var total = await tours.CountAsync(ct);
        var options = await tours
            .OrderByDescending(tour => tour.Id)
            .Take(Math.Clamp(request.Limit, 1, ContractConstants.MaxTourOptions))
            .Select(tour => new GetTourOptionDto(tour.Id, tour.Name, tour.Identifier, tour.Schedule.StartDate))
            .ToArrayAsync(ct);
        return new GetTourOptionsDto(options, Math.Max(total, options.Length));
    }

    /// <inheritdoc />
    public async Task<GetTourDto?> GetTourById(Guid id, CancellationToken ct) =>
        (await ReadTourDetail(dbContext.Tours.Where(tour => tour.Id == id), ct))?.Value;

    /// <inheritdoc />
    public async Task<Versioned<GetTourDto>?> GetActiveTourById(Guid id, CancellationToken ct) =>
        await ReadTourDetail(dbContext.Tours.Where(tour => tour.Id == id && tour.RetirementId == null), ct);

    private static async Task<Versioned<GetTourDto>?> ReadTourDetail(IQueryable<Tour> tours, CancellationToken ct)
    {
        var row = await tours.Select(tour => new
        {
            Tour = tour,
            HasBookings = tour.Bookings.Any(),
            // WHY: Match Tour.CurrentCustomerCount without materializing the booking history.
            CurrentCustomerCount = tour.Bookings.Where(booking => booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed)
                .Sum(booking => booking.CompanionCustomer == null ? 1 : 2)
        }).SingleOrDefaultAsync(ct);
        return row is null ? null : new Versioned<GetTourDto>(MapTour(row.Tour, row.CurrentCustomerCount, row.HasBookings), row.Tour.Version);
    }

    /// <inheritdoc />
    public async Task<GetTourRetirementDto?> GetTourRetirement(Guid id, CancellationToken ct)
    {
        return await dbContext.Tours
            .Where(tour => tour.Id == id && tour.RetiredAt.HasValue)
            .Select(tour => new GetTourRetirementDto
            {
                TourId = tour.Id,
                RetiredAt = tour.RetiredAt.GetValueOrDefault(),
                CompletedAt = tour.CatalogRetirementAppliedAt
            })
            .SingleOrDefaultAsync(ct);
    }

    private static GetTourDto MapTour(Tour tour, int currentCustomerCount, bool hasBookings) => new()
    {
        Id = tour.Id,
        Identifier = tour.Identifier,
        Name = tour.Name,
        StartDate = tour.Schedule.StartDate,
        EndDate = tour.Schedule.EndDate,
        Price = tour.Pricing.BasePrice,
        SingleRoomSupplementPrice = tour.Pricing.SingleRoomSupplementPrice,
        RegularBikePrice = tour.Pricing.RegularBikePrice,
        EBikePrice = tour.Pricing.EBikePrice,
        Currency = tour.Pricing.Currency.Code,
        IncludedServices = [.. tour.IncludedServices],
        MinCustomers = tour.Capacity.MinCustomers,
        MaxCustomers = tour.Capacity.MaxCustomers,
        CurrentCustomerCount = currentCustomerCount,
        HasBookings = hasBookings,
        AvailableSpots = tour.Capacity.AvailableSpotsAt(currentCustomerCount),
        IsFullyBooked = tour.Capacity.IsFullAt(currentCustomerCount),
        IsAtMinimumCapacity = tour.Capacity.HasReachedMinimum(currentCustomerCount)
    };

    /// <summary>The customers staff can look up. An erased customer is kept only for the records that name them.</summary>
    private IQueryable<Customer> ListedCustomers => dbContext.Customers.Where(customer => customer.AnonymizedAt == null);

    /// <inheritdoc />
    public async Task<GetCustomerPageDto> GetCustomerPage(
        string? page, CustomerPageSort sort, bool descending, CustomerFieldAccess access, CancellationToken ct)
    {
        var masked = access == CustomerFieldAccess.Masked;
        if (masked && sort != CustomerPageSort.Name)
        {
            throw new ArgumentException("A masked read cannot sort by a field that it hides.", nameof(sort));
        }

        var customers = ListedCustomers;
        var total = await customers.CountAsync(ct);
        var window = PageWindow.Create(page, ContractConstants.CustomerListPageSize, total);
        var ordered = sort switch
        {
            CustomerPageSort.Email => OrderBy(customers, customer => customer.ContactInfo.Email, descending),
            CustomerPageSort.Nationality => OrderBy(customers, customer => customer.PersonalInfo.Nationality, descending),
            _ => descending
                ? customers.OrderByDescending(customer => customer.PersonalInfo.FirstName)
                    .ThenByDescending(customer => customer.PersonalInfo.LastName)
                : customers.OrderBy(customer => customer.PersonalInfo.FirstName)
                    .ThenBy(customer => customer.PersonalInfo.LastName)
        };

        var pageRows = ordered.ThenBy(customer => customer.Id).Skip(window.Skip).Take(window.Take);
        if (masked)
        {
            var names = await pageRows
                .Select(customer => new { customer.Id, customer.PersonalInfo.FirstName, customer.PersonalInfo.LastName })
                .ToArrayAsync(ct);
            var maskedItems = names.Select(row => new GetCustomerListItemDto(row.Id, row.FirstName, row.LastName, null, null, null)).ToArray();
            return new GetCustomerPageDto(maskedItems, Math.Max(total, maskedItems.Length), FieldsMasked: true);
        }

        var rows = await pageRows
            .Select(customer => new
            {
                customer.Id,
                customer.PersonalInfo.FirstName,
                customer.PersonalInfo.LastName,
                customer.ContactInfo.Email,
                customer.ContactInfo.Mobile,
                customer.PersonalInfo.Nationality
            })
            .ToArrayAsync(ct);
        var items = rows.Select(row => new GetCustomerListItemDto(
            row.Id, row.FirstName, row.LastName, row.Email.Value, row.Mobile.Value, row.Nationality)).ToArray();
        return new GetCustomerPageDto(items, Math.Max(total, items.Length));
    }

    /// <inheritdoc />
    public async Task<GetCustomerOptionsDto> SearchCustomerOptions(CustomerOptionSearchDto request, CustomerFieldAccess access, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var customers = ListedCustomers;
        if (request.ExcludedCustomerId is { } excludedId)
        {
            customers = customers.Where(customer => customer.Id != excludedId);
        }

        var key = SearchKey.Of(request.Query);
        if (Guid.TryParse(key, out var id))
        {
            customers = customers.Where(customer => customer.Id == id);
        }
        else if (key.Length > 0)
        {
            var pattern = SqlLikePattern.ContainsLiteral(key);
            customers = customers.Where(customer => EF.Functions.ILike(
                EF.Functions.Unaccent(customer.PersonalInfo.FirstName + " " + customer.PersonalInfo.LastName),
                EF.Functions.Unaccent(pattern), SqlLikePattern.EscapeCharacter));
        }

        var total = await customers.CountAsync(ct);
        var choices = customers
            .OrderBy(customer => customer.PersonalInfo.FirstName)
            .ThenBy(customer => customer.PersonalInfo.LastName)
            .ThenBy(customer => customer.Id)
            .Take(Math.Clamp(request.Limit, 1, ContractConstants.MaxCustomerOptions));
        var items = await ProjectChoices(choices, access, ct);
        return new GetCustomerOptionsDto(items, Math.Max(total, items.Length));
    }

    private static async Task<GetCustomerOptionDto[]> ProjectChoices(
        IQueryable<Customer> choices, CustomerFieldAccess access, CancellationToken ct)
    {
        if (access == CustomerFieldAccess.Full)
        {
            var full = await choices
                .Select(customer => new
                {
                    customer.Id,
                    customer.PersonalInfo.FirstName,
                    customer.PersonalInfo.LastName,
                    customer.ContactInfo.Email,
                    customer.PhysicalInfo.BikeType
                })
                .ToArrayAsync(ct);
            return [.. full.Select(row => new GetCustomerOptionDto(
                row.Id, row.FirstName, row.LastName, row.Email.Value, CustomerMapper.MapToBikeTypeDto(row.BikeType)))];
        }

        var names = await choices
            .Select(customer => new
            {
                customer.Id,
                customer.PersonalInfo.FirstName,
                customer.PersonalInfo.LastName,
                customer.PhysicalInfo.BikeType
            })
            .ToArrayAsync(ct);
        return [.. names.Select(row => new GetCustomerOptionDto(
            row.Id, row.FirstName, row.LastName, null, CustomerMapper.MapToBikeTypeDto(row.BikeType)))];
    }

    /// <inheritdoc />
    public async Task<Versioned<CustomerDetailsDto>?> GetCustomerDetailsById(Guid id, CancellationToken ct)
    {
        var customer = await dbContext.Customers.FindAsync([id], ct);
        return customer is null ? null : new Versioned<CustomerDetailsDto>(MapCustomer(customer), customer.Version);
    }

    private static CustomerDetailsDto MapCustomer(Customer customer) => new()
    {
        Id = customer.Id,
        PersonalInfo = new PersonalInfoDto
        {
            FirstName = customer.PersonalInfo.FirstName,
            LastName = customer.PersonalInfo.LastName,
            BirthDate = customer.PersonalInfo.BirthDate.Value,
            Gender = customer.PersonalInfo.Gender,
            Nationality = customer.PersonalInfo.Nationality,
            Occupation = customer.PersonalInfo.Occupation
        },
        IdentificationInfo = new IdentificationInfoDto
        {
            NationalId = customer.IdentificationInfo.NationalId,
            IdNationality = customer.IdentificationInfo.IdNationality
        },
        ContactInfo = new ContactInfoDto
        {
            Email = customer.ContactInfo.Email.Value,
            Mobile = customer.ContactInfo.Mobile.Value,
            Instagram = customer.ContactInfo.Instagram,
            Facebook = customer.ContactInfo.Facebook
        },
        Address = new AddressDto
        {
            Street = customer.Address.Street,
            Complement = customer.Address.Complement,
            Neighborhood = customer.Address.Neighborhood,
            PostalCode = customer.Address.PostalCode,
            City = customer.Address.City,
            State = customer.Address.State!, // WHY: Required of every customer, see AddressDefinition.
            Country = customer.Address.Country.Value
        },
        PhysicalInfo = new PhysicalInfoDto
        {
            WeightKg = customer.PhysicalInfo.WeightKg,
            HeightCentimeters = customer.PhysicalInfo.HeightCentimeters,
            BikeType = BookingMapper.MapToBikeTypeDto(customer.PhysicalInfo.BikeType)
        },
        AccommodationPreferences = new AccommodationPreferencesDto
        {
            RoomType = BookingMapper.MapToRoomTypeDto(customer.AccommodationPreferences.RoomType),
            BedType = BookingMapper.MapToBedTypeDto(customer.AccommodationPreferences.BedType),
            CompanionId = customer.AccommodationPreferences.CompanionId
        },
        EmergencyContact = new EmergencyContactDto
        {
            Name = customer.EmergencyContact.Name,
            Mobile = customer.EmergencyContact.Mobile.Value
        },
        MedicalInfo = new MedicalInfoDto
        {
            Allergies = customer.MedicalInfo.Allergies,
            AdditionalInfo = customer.MedicalInfo.AdditionalInfo
        }
    };

    /// <inheritdoc />
    public async Task<GetBookingPageDto> GetBookingPage(string? page, BookingPageSort sort, bool descending, CancellationToken ct)
    {
        var bookings = dbContext.Tours.SelectMany(tour => tour.Bookings);
        var counts = await bookings
            .GroupBy(booking => booking.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, ct);
        var overview = new BookingOverviewCountsDto(
            counts.Values.Sum(),
            counts.GetValueOrDefault(BookingStatus.Pending),
            counts.GetValueOrDefault(BookingStatus.Confirmed),
            counts.GetValueOrDefault(BookingStatus.Completed),
            counts.GetValueOrDefault(BookingStatus.Cancelled));
        var window = PageWindow.Create(page, ContractConstants.BookingListPageSize, overview.Total);

        var rows = await OrderBookingPage(bookings, sort, descending)
            .Skip(window.Skip)
            .Take(window.Take)
            .ToArrayAsync(ct);

        return new GetBookingPageDto(await ReadBookingRows(rows, ct), overview);
    }

    /// <inheritdoc />
    public async Task<GetBookingHistoryPageDto> GetTourBookingPage(Guid tourId, string? page, BookingPageSort sort, bool descending,
        CancellationToken ct) =>
        await ReadBookingHistoryPage(dbContext.Tours.Where(tour => tour.Id == tourId).SelectMany(tour => tour.Bookings),
            page, sort, descending, ct);

    /// <inheritdoc />
    public async Task<GetBookingHistoryPageDto> GetCustomerBookingPage(Guid customerId, string? page, BookingPageSort sort, bool descending,
        CancellationToken ct) =>
        await ReadBookingHistoryPage(BookingsForCustomer(customerId), page,
            sort == BookingPageSort.Default ? BookingPageSort.BookingDate : sort,
            sort == BookingPageSort.Default || descending, ct);

    private IQueryable<Booking> BookingsForCustomer(Guid customerId) =>
        dbContext.Tours.SelectMany(tour => tour.Bookings)
            .Where(booking => booking.PrincipalCustomer.CustomerId == customerId ||
                (booking.CompanionCustomer != null && booking.CompanionCustomer.CustomerId == customerId));

    private async Task<GetBookingHistoryPageDto> ReadBookingHistoryPage(
        IQueryable<Booking> bookings, string? page, BookingPageSort sort, bool descending, CancellationToken ct)
    {
        var total = await bookings.CountAsync(ct);
        if (total == 0)
        {
            return new GetBookingHistoryPageDto([], 0);
        }

        var window = PageWindow.Create(page, ContractConstants.BookingListPageSize, total);
        var rows = await OrderBookingPage(bookings, sort, descending)
            .Skip(window.Skip)
            .Take(window.Take)
            .ToArrayAsync(ct);
        var items = await ReadBookingRows(rows, ct);
        return new GetBookingHistoryPageDto(items, Math.Max(total, items.Count));
    }

    private IQueryable<Booking> OrderBookingPage(IQueryable<Booking> bookings, BookingPageSort sort, bool descending)
    {
        if (sort == BookingPageSort.TotalPrice)
        {
            // WHY: SQL ordering mirrors the booking price breakdown; PostgreSQL rounds a numeric half away from zero, as the domain does.
            // The DTO still reads the domain amount.
            var priced = bookings.Select(booking => new
            {
                Booking = booking,
                Subtotal = booking.BasePrice + booking.RoomAdditionalCost + booking.PrincipalCustomer.BikePrice +
                           (booking.CompanionCustomer == null ? 0m : booking.CompanionCustomer.BikePrice)
            });

            return OrderBy(priced, item => item.Subtotal -
                    (item.Booking.Discount.Type == DiscountType.Percentage
                        ? Math.Round(item.Subtotal * (item.Booking.Discount.Amount / 100m), 2)
                        : item.Booking.Discount.Type == DiscountType.Absolute ? item.Booking.Discount.Amount : 0m), descending)
                .ThenBy(item => item.Booking.Id)
                .Select(item => item.Booking);
        }

        var ordered = sort switch
        {
            BookingPageSort.BookingDate => OrderBy(bookings, booking => booking.BookingDate, descending),
            BookingPageSort.TourName => OrderBy(bookings, booking => dbContext.Tours
                .Where(tour => tour.Id == booking.TourId)
                .Select(tour => tour.Name)
                .FirstOrDefault(), descending),
            BookingPageSort.CustomerName => OrderBy(bookings, booking => dbContext.Customers
                .Where(customer => customer.Id == booking.PrincipalCustomer.CustomerId)
                .Select(customer => customer.PersonalInfo.FirstName + " " + customer.PersonalInfo.LastName)
                .FirstOrDefault(), descending),
            _ => bookings.OrderByDescending(booking => booking.Status == BookingStatus.Cancelled)
                .ThenByDescending(booking => booking.BookingDate),
        };
        return ordered.ThenBy(booking => booking.Id);
    }

    private static IOrderedQueryable<T> OrderBy<T, TKey>(
        IQueryable<T> query, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);

    private async Task<IReadOnlyList<GetBookingDto>> ReadBookingRows(IReadOnlyList<Booking> bookings, CancellationToken ct)
    {
        await histories.Attach(bookings, QueryTrackingBehavior.NoTracking, ct);
        var tourIds = bookings.Select(b => b.TourId).Distinct().ToArray();
        var customerIds = bookings.Select(b => b.PrincipalCustomer.CustomerId)
            .Concat(bookings.Where(b => b.CompanionCustomer != null).Select(b => b.CompanionCustomer!.CustomerId))
            .Distinct();

        var tours = await dbContext.Tours
            .Where(t => tourIds.AsEnumerable().Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, ct);

        var customers = await dbContext.Customers
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, ct);

        return
        [
            ..bookings.Select(b =>
            {
                var tour = tours[b.TourId];
                var customer = customers[b.PrincipalCustomer.CustomerId];
                var companion = b.CompanionCustomer != null ? customers[b.CompanionCustomer.CustomerId] : null;

                return new GetBookingDto
                {
                    Id = b.Id,
                    TourId = b.TourId,
                    TourIdentifier = tour.Identifier,
                    TourName = tour.Name,
                    CustomerId = b.PrincipalCustomer.CustomerId,
                    CustomerName = $"{customer.PersonalInfo.FirstName} {customer.PersonalInfo.LastName}",
                    CompanionId = b.CompanionCustomer?.CustomerId,
                    CompanionName = companion != null
                        ? $"{companion.PersonalInfo.FirstName} {companion.PersonalInfo.LastName}"
                        : null,
                    RoomType = BookingMapper.MapToRoomTypeDto(b.RoomType),
                    PrincipalBikeType = BookingMapper.MapToBikeTypeDto(b.PrincipalCustomer.BikeType),
                    CompanionBikeType = b.CompanionCustomer is not null
                        ? BookingMapper.MapToBikeTypeDto(b.CompanionCustomer.BikeType)
                        : null,
                    BookingDate = b.BookingDate,
                    Status = BookingMapper.MapToBookingStatusDto(b.Status),
                    CanModifyBookedServices = b.CanModifyBookedServices,
                    CanBeConfirmed = b.CanBeConfirmed,
                    CanBeCompleted = b.CanBeCompleted,
                    CanBeCancelled = b.CanBeCancelled,
                    CanBeRemoved = b.CanBeRemoved,
                    PaymentStatus = BookingMapper.MapToPaymentStatusDto(b.PaymentStatus),
                    TotalPrice = b.TotalPrice,
                    DiscountType = BookingMapper.MapToDiscountTypeDto(b.Discount.Type),
                    DiscountAmount = b.Discount.Amount,
                    DiscountReason = b.Discount.Reason,
                    Notes = b.Notes,

                    FinancialVersion = b.FinancialHistory?.Version,
                    ApprovedObligation = b.FinancialHistory?.ApprovedSchedule?.Obligation.Amount,
                    AmountPaid = b.AmountPaid,
                    RemainingBalance = b.RemainingBalance,
                    Currency = tour.Pricing.Currency.Code
                };
            })
        ];
    }

    /// <inheritdoc />
    public async Task<GetBookingDto?> GetBookingById(Guid id, CancellationToken ct)
    {
        var (booking, missingCustomer) = await ReadBookingProjection(id, ct);
        if (missingCustomer is { } customer)
        {
            var label = customer.Source == DocumentSourceKind.CompanionCustomer ? "Companion customer" : "Customer";
            throw new InvalidOperationException($"{label} {customer.Id} not found for booking {id}");
        }

        return booking;
    }

    /// <inheritdoc />
    public async Task<DocumentBookingSourceRead> ReadBooking(Guid bookingId, CancellationToken ct)
    {
        var (booking, missingCustomer) = await ReadBookingProjection(bookingId, ct);
        return missingCustomer?.Source switch
        {
            DocumentSourceKind.PrimaryCustomer => DocumentBookingSourceRead.MissingPrimaryCustomer(),
            DocumentSourceKind.CompanionCustomer => DocumentBookingSourceRead.MissingCompanionCustomer(),
            _ => booking is null ? DocumentBookingSourceRead.MissingBooking() : DocumentBookingSourceRead.Found(booking),
        };
    }

    private async Task<(GetBookingDto? Booking, (Guid Id, DocumentSourceKind Source)? MissingCustomer)> ReadBookingProjection(
        Guid id, CancellationToken ct)
    {
        var booking = await dbContext.Tours
            .SelectMany(t => t.Bookings)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (booking is null)
        {
            return (null, null);
        }

        await histories.Attach([booking], QueryTrackingBehavior.NoTracking, ct);
        var tour = await dbContext.Tours.FindAsync([booking.TourId], ct)
                   ?? throw new InvalidOperationException($"Tour {booking.TourId} not found for booking {booking.Id}");
        var customer = await dbContext.Customers.FindAsync([booking.PrincipalCustomer.CustomerId], ct);
        if (customer is null)
        {
            return (null, (booking.PrincipalCustomer.CustomerId, DocumentSourceKind.PrimaryCustomer));
        }

        var companionReference = booking.CompanionCustomer;
        var companion = companionReference is null
            ? null
            : await dbContext.Customers.FindAsync([companionReference.CustomerId], ct);
        if (companionReference is not null && companion is null)
        {
            return (null, (companionReference.CustomerId, DocumentSourceKind.CompanionCustomer));
        }

        return (new GetBookingDto
        {
            Id = booking.Id,
            TourId = booking.TourId,
            TourIdentifier = tour.Identifier,
            TourName = tour.Name,
            CustomerId = booking.PrincipalCustomer.CustomerId,
            CustomerName = $"{customer.PersonalInfo.FirstName} {customer.PersonalInfo.LastName}",
            CompanionId = booking.CompanionCustomer?.CustomerId,
            CompanionName = companion is not null
                ? $"{companion.PersonalInfo.FirstName} {companion.PersonalInfo.LastName}"
                : null,
            RoomType = BookingMapper.MapToRoomTypeDto(booking.RoomType),
            PrincipalBikeType = BookingMapper.MapToBikeTypeDto(booking.PrincipalCustomer.BikeType),
            CompanionBikeType = booking.CompanionCustomer is not null
                ? BookingMapper.MapToBikeTypeDto(booking.CompanionCustomer.BikeType)
                : null,
            BookingDate = booking.BookingDate,
            Status = BookingMapper.MapToBookingStatusDto(booking.Status),
            CanModifyBookedServices = booking.CanModifyBookedServices,
            CanBeConfirmed = booking.CanBeConfirmed,
            CanBeCompleted = booking.CanBeCompleted,
            CanBeCancelled = booking.CanBeCancelled,
            CanBeRemoved = booking.CanBeRemoved,
            PaymentStatus = BookingMapper.MapToPaymentStatusDto(booking.PaymentStatus),
            TotalPrice = booking.TotalPrice,
            DiscountType = BookingMapper.MapToDiscountTypeDto(booking.Discount.Type),
            DiscountAmount = booking.Discount.Amount,
            DiscountReason = booking.Discount.Reason,
            Notes = booking.Notes,

            FinancialVersion = booking.FinancialHistory?.Version,
            ApprovedObligation = booking.FinancialHistory?.ApprovedSchedule?.Obligation.Amount,
            AmountPaid = booking.AmountPaid,
            RemainingBalance = booking.RemainingBalance,
            Currency = tour.Pricing.Currency.Code
        }, null);
    }

}
