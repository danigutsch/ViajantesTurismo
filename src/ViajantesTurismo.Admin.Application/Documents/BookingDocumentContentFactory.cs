using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Builds the content of a booking document from its booking and tour sources and a registered template.</summary>
/// <param name="booking">The booking projection.</param>
/// <param name="tour">The tour projection.</param>
/// <param name="template">The current approved template version.</param>
/// <param name="branding">The captured branding snapshot.</param>
internal delegate Result<DocumentDraftContent> BookingDocumentContentFactory(
    GetBookingDto booking, GetTourDto tour, DocumentTemplate template, DocumentBrandingSnapshotValues branding);
