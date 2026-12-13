using SharedKernel.HttpClients;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the tour of the form that adds or edits it.</summary>
internal sealed class TourRecord(IToursApiClient tours)
    : ICreatedRecord<CreateTourDto>, IUpdatableRecord<CreateTourDto>
{
    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateTourDto request, CancellationToken ct) => await tours.CreateTour(request, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<CreateTourDto>> ReadStored(CreateTourDto request, CancellationToken ct)
    {
        var outcome = await tours.GetTourById(request.Id, ct);
        return outcome.Find(ToRequest);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Update(CreateTourDto request, string entityTag, CancellationToken ct) =>
        await tours.UpdateTour(
            request.Id,
            new UpdateTourDto
            {
                Identifier = request.Identifier,
                Name = request.Name,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Price = request.Price,
                SingleRoomSupplementPrice = request.SingleRoomSupplementPrice,
                RegularBikePrice = request.RegularBikePrice,
                EBikePrice = request.EBikePrice,
                Currency = request.Currency,
                IncludedServices = request.IncludedServices,
                MinCustomers = request.MinCustomers,
                MaxCustomers = request.MaxCustomers
            },
            entityTag,
            ct);

    /// <inheritdoc />
    public bool AreSame(CreateTourDto first, CreateTourDto second) =>
        Comparable(first) == Comparable(second)
        && StringSanitizer.SanitizeCollection(first.IncludedServices).SequenceEqual(StringSanitizer.SanitizeCollection(second.IncludedServices), StringComparer.Ordinal);

    private static CreateTourDto Comparable(CreateTourDto tour) => tour with
    {
        Identifier = ComparableText.Line(tour.Identifier),
        Name = ComparableText.Line(tour.Name),
        Price = NumericSanitizer.SanitizePrice(tour.Price),
        SingleRoomSupplementPrice = NumericSanitizer.SanitizePrice(tour.SingleRoomSupplementPrice),
        RegularBikePrice = NumericSanitizer.SanitizePrice(tour.RegularBikePrice),
        EBikePrice = NumericSanitizer.SanitizePrice(tour.EBikePrice),
        IncludedServices = Array.Empty<string>()
    };

    /// <summary>Returns the stored details as the values that a form sends.</summary>
    /// <param name="stored">The stored record.</param>
    public static CreateTourDto ToRequest(GetTourDto stored) => new()
    {
        Id = stored.Id,
        Identifier = stored.Identifier,
        Name = stored.Name,
        StartDate = stored.StartDate,
        EndDate = stored.EndDate,
        Price = stored.Price,
        SingleRoomSupplementPrice = stored.SingleRoomSupplementPrice,
        RegularBikePrice = stored.RegularBikePrice,
        EBikePrice = stored.EBikePrice,
        Currency = stored.Currency,
        IncludedServices = stored.IncludedServices,
        MinCustomers = stored.MinCustomers,
        MaxCustomers = stored.MaxCustomers
    };
}
