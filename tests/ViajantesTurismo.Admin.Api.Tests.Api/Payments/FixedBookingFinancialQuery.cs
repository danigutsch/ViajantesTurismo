using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Financial read model that knows one booking, or none, and records the actor of each evidence read.</summary>
/// <param name="knownBookingId">The only booking with a financial history, or null when no booking has one.</param>
internal sealed class FixedBookingFinancialQuery(Guid? knownBookingId) : IPaymentFinancialQueryService
{
    private readonly List<string> evidenceActors = [];

    /// <summary>Gets the actors that read unmasked evidence, in order.</summary>
    public IReadOnlyList<string> EvidenceActors => evidenceActors;

    /// <inheritdoc />
    public Task<GetBookingFinancialHistoryDto?> GetByBookingId(Guid bookingId, CancellationToken ct) =>
        Task.FromResult(History(bookingId));

    /// <inheritdoc />
    public Task<GetBookingFinancialHistoryDto?> GetSensitiveDetails(Guid bookingId, string actorId, CancellationToken ct)
    {
        evidenceActors.Add(actorId);
        return Task.FromResult(History(bookingId));
    }

    /// <inheritdoc />
    public Task<GetBookingFinancialPageDto?> GetPage(Guid bookingId, BookingFinancialPageRequestDto request, CancellationToken ct) =>
        Task.FromResult(Page(bookingId));

    /// <inheritdoc />
    public Task<GetBookingFinancialPageDto?> GetSensitivePage(Guid bookingId, string actorId, BookingFinancialPageRequestDto request, CancellationToken ct)
    {
        evidenceActors.Add(actorId);
        return Task.FromResult(Page(bookingId));
    }

    private GetBookingFinancialPageDto? Page(Guid bookingId) =>
        History(bookingId) is { } history ? new GetBookingFinancialPageDto { History = history, Windows = [] } : null;

    private GetBookingFinancialHistoryDto? History(Guid bookingId) => bookingId != knownBookingId
        ? null
        : new GetBookingFinancialHistoryDto
        {
            BookingId = bookingId,
            Version = 7,
            ObligationCurrency = "EUR",
            TermsStale = false,
            ApprovedObligationEuro = 0,
            OutstandingEuro = 0,
            UnallocatedEuroCredit = 0,
            BusinessDate = new DateOnly(2030, 1, 5),
            Overdue = false,
            Schedules = [],
            Quotes = [],
            Receipts = [],
            Reconciliations = [],
            Allocations = [],
            Refunds = [],
            Reversals = [],
            Reviews = []
        };
}
