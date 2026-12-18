using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Query service whose tours, customers and bookings are all missing or empty.</summary>
internal sealed class MissingDocumentSourceQueries : IQueryService, IDocumentSourceQuery
{
    /// <inheritdoc />
    public Task<GetTourPageDto> GetTourPage(string? page, TourPageSort sort, bool descending, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<GetTourOptionsDto> SearchTourOptions(TourOptionSearchDto request, CancellationToken ct) => throw new NotSupportedException();
    /// <summary>Returns no tour.</summary>
    public Task<GetTourDto?> GetTourById(Guid id, CancellationToken ct) => Task.FromResult<GetTourDto?>(null);
    /// <inheritdoc />
    public Task<Versioned<GetTourDto>?> GetActiveTourById(Guid id, CancellationToken ct) => Task.FromResult<Versioned<GetTourDto>?>(null);
    /// <inheritdoc />
    public Task<GetTourRetirementDto?> GetTourRetirement(Guid id, CancellationToken ct) => Task.FromResult<GetTourRetirementDto?>(null);
    /// <inheritdoc />
    public Task<GetCustomerPageDto> GetCustomerPage(string? page, CustomerPageSort sort, bool descending, CustomerFieldAccess access, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<GetCustomerOptionsDto> SearchCustomerOptions(CustomerOptionSearchDto request, CustomerFieldAccess access, CancellationToken ct) =>
        throw new NotSupportedException();
    /// <summary>Returns no customer details.</summary>
    public Task<Versioned<CustomerDetailsDto>?> GetCustomerDetailsById(Guid id, CancellationToken ct) =>
        Task.FromResult<Versioned<CustomerDetailsDto>?>(null);
    /// <inheritdoc />
    public Task<GetBookingPageDto> GetBookingPage(string? page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        throw new NotSupportedException();
    /// <inheritdoc />
    public Task<GetBookingHistoryPageDto> GetTourBookingPage(Guid tourId, string? page, BookingPageSort sort, bool descending,
        CancellationToken ct) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task<GetBookingHistoryPageDto> GetCustomerBookingPage(Guid customerId, string? page, BookingPageSort sort, bool descending,
        CancellationToken ct) => throw new NotSupportedException();

    /// <summary>Returns no booking.</summary>
    public Task<GetBookingDto?> GetBookingById(Guid id, CancellationToken ct) => Task.FromResult<GetBookingDto?>(null);

    /// <inheritdoc />
    public Task<DocumentBookingSourceRead> ReadBooking(Guid bookingId, CancellationToken ct) =>
        Task.FromResult(DocumentBookingSourceRead.MissingBooking());
}
