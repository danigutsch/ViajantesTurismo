using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Provides typed access to Admin generated-document operations.</summary>
public interface IDocumentsApiClient
{
    /// <summary>Gets a generated document revision by identifier.</summary>
    Task<HttpOutcome<GetDocumentDto>> GetDocumentById(Guid id, CancellationToken ct);

    /// <summary>Lists every revision of the contract and partner briefing of a booking, without their content.</summary>
    Task<HttpOutcome<IReadOnlyList<GetDocumentSummaryDto>>> ListForBooking(Guid bookingId, CancellationToken ct);

    /// <summary>Generates a contract draft using a stable key retained by the caller across retries.</summary>
    /// <param name="bookingId">The booking whose contract draft is generated.</param>
    /// <param name="idempotencyKey">The required opaque key, retained unchanged for every retry of this logical command.</param>
    /// <param name="ct">The caller cancellation token.</param>
    /// <returns>The document HTTP outcome.</returns>
    Task<HttpOutcome<GetDocumentDto>> GenerateContractDraft(Guid bookingId, string idempotencyKey, CancellationToken ct);

    /// <summary>Starts or resumes staff review of a document draft.</summary>
    Task<HttpOutcome<GetDocumentDto>> BeginReview(Guid documentId, CancellationToken ct);

    /// <summary>Requests changes to a document draft.</summary>
    Task<HttpOutcome<GetDocumentDto>> RequestChanges(Guid documentId, CancellationToken ct);

    /// <summary>Acknowledges the source or template changes of a regenerated document draft.</summary>
    Task<HttpOutcome<GetDocumentDto>> AcknowledgeChanges(Guid documentId, CancellationToken ct);

    /// <summary>Updates one staff-editable document field.</summary>
    Task<HttpOutcome<GetDocumentDto>> UpdateField(Guid documentId, string fieldId, UpdateDocumentFieldDto dto, CancellationToken ct);

    /// <summary>Approves a document draft for finalization.</summary>
    Task<HttpOutcome<GetDocumentDto>> Approve(Guid documentId, CancellationToken ct);

    /// <summary>Finalizes a document artifact.</summary>
    Task<HttpOutcome<GetDocumentDto>> Finalize(Guid documentId, CancellationToken ct);

    /// <summary>Generates a replacement revision using a stable key retained by the caller across retries.</summary>
    /// <param name="documentId">The document whose replacement revision is generated.</param>
    /// <param name="idempotencyKey">The required opaque key, retained unchanged for every retry of this logical command.</param>
    /// <param name="ct">The caller cancellation token.</param>
    /// <returns>The document HTTP outcome.</returns>
    Task<HttpOutcome<GetDocumentDto>> Regenerate(Guid documentId, string idempotencyKey, CancellationToken ct);

    /// <summary>Voids a document using the server-defined bounded reason code.</summary>
    Task<HttpOutcome<GetDocumentDto>> Void(Guid documentId, CancellationToken ct);

    /// <summary>Downloads a finalized HTML artifact through the Admin API.</summary>
    Task<DocumentArtifactResponse?> DownloadFinalizedArtifact(Guid documentId, CancellationToken ct);

    /// <summary>Places a disposition hold on the lineage of a document.</summary>
    Task<HttpOutcome<GetDocumentHoldDto>> PlaceHold(Guid documentId, CreateDocumentHoldDto dto, CancellationToken ct);

    /// <summary>Lists every hold, released or not, on the lineage of a document.</summary>
    Task<HttpOutcome<IReadOnlyList<GetDocumentHoldDto>>> ListHolds(Guid documentId, CancellationToken ct);

    /// <summary>Requests the release of a disposition hold with an opaque reason code; with two or more active staff members it stays pending. A repeat with the same identifier is a conflict with the location and the current state of the hold.</summary>
    Task<HttpOutcome<GetDocumentHoldDto>> ReleaseHold(Guid documentId, Guid holdId, ReleaseDocumentHoldDto dto, CancellationToken ct);

    /// <summary>Approves the pending release of a disposition hold; the approver must be a different active staff member.</summary>
    Task<HttpOutcome<GetDocumentHoldDto>> ApproveHoldRelease(Guid documentId, Guid holdId, CancellationToken ct);

    /// <summary>Withdraws the pending release of a disposition hold; the hold stays in effect and a new release can be requested.</summary>
    Task<HttpOutcome<GetDocumentHoldDto>> WithdrawHoldRelease(Guid documentId, Guid holdId, CancellationToken ct);

    /// <summary>Lists one bounded page of holds across documents.</summary>
    /// <param name="query">The state, basis, released-since and paging filters.</param>
    /// <param name="ct">The caller cancellation token.</param>
    /// <returns>The overview page HTTP outcome.</returns>
    Task<HttpOutcome<GetDocumentHoldOverviewPageDto>> ListHoldOverview(DocumentHoldOverviewQuery query, CancellationToken ct);
}
