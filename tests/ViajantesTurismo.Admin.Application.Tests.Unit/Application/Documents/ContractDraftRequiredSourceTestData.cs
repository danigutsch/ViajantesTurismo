using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Builds the contract generation handler and sources used by the required-source matrix tests.</summary>
internal static class ContractDraftRequiredSourceTestData
{
    /// <summary>Creates an accepted booking projection with a bound companion on the test tour.</summary>
    public static GetBookingDto CompanionBooking(DocumentTourTestData tourData) => DtoBuilders.BuildBookingDto(
        id: tourData.BookingId,
        tourId: tourData.TourId,
        customerName: "Ada Lovelace",
        companionId: Guid.CreateVersion7(),
        companionName: "Charles Babbage",
        status: BookingStatusDto.Confirmed);

    /// <summary>Creates a generation command for the current tour service contract template.</summary>
    public static GenerateContractDraftCommand CreateCommand(Guid bookingId) => new(
        bookingId, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

    /// <summary>Creates a generation handler reading the given sources, with a fresh store and unit of work.</summary>
    public static (GenerateContractDraftCommandHandler Handler, FakeDocumentStore Store, FakeUnitOfWork UnitOfWork) CreateHandler(
        IDocumentSourceQuery sources, DocumentTourTestData tourData)
    {
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));
        return (handler, store, unitOfWork);
    }
}
