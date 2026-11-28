using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Reads the current source version of booking and tour documents from the booking and tour read models.</summary>
internal sealed class DocumentSourceVersionReader(IDocumentSourceQuery queryService) : IDocumentSourceVersionReader
{
    /// <inheritdoc />
    public async Task<DocumentSourceVersionRead> Read(Guid bookingId, CancellationToken ct)
    {
        var source = await queryService.ReadBooking(bookingId, ct);
        if (source.Result.IsFailure)
        {
            return new DocumentSourceVersionRead(source.Result.ConvertError<GetBookingDto, string>(), source.MissingSource);
        }

        var booking = source.Result.Value;
        var tour = await queryService.GetTourById(booking.TourId, ct);
        if (tour is null)
        {
            return DocumentSourceVersionRead.Missing(DocumentSourceKind.Tour, TourErrors.TourNotFound());
        }

        return DocumentSourceVersionRead.Found(ContractDocumentDraftFactory.CreateSourceVersion(booking, tour));
    }

    /// <inheritdoc />
    public async Task<DocumentSourceVersionRead> ReadTour(Guid tourId, CancellationToken ct)
    {
        var tour = await queryService.GetTourById(tourId, ct);
        return tour is null
            ? DocumentSourceVersionRead.Missing(DocumentSourceKind.Tour, TourErrors.TourNotFound())
            : DocumentSourceVersionRead.Found(TourPresentationDraftFactory.CreateSourceVersion(tour));
    }
}
