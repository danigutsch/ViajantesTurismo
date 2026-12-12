using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Runs the Admin-only, audited data-subject request cases through the authenticated Admin API.</summary>
public interface ISubjectRequestApiClient
{
    /// <summary>Lists the most recent cases.</summary>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome<GetSubjectRequestsDto>> List(CancellationToken ct);

    /// <summary>Opens a case. A repeat with the same identifier opens no second case.</summary>
    /// <param name="request">The case identifier, kind, subject, opaque reference and receipt date.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome. When the API already has a case with this identifier, a conflict with its location; it can differ from the request.</returns>
    Task<HttpOutcome> Open(CreateSubjectRequestDto request, CancellationToken ct);

    /// <summary>Records how the requester's identity was verified.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="request">The method and opaque evidence reference.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> VerifyIdentity(Guid caseId, VerifySubjectIdentityDto request, CancellationToken ct);

    /// <summary>Closes a case without fulfilment.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="request">The opaque reason code.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> Reject(Guid caseId, RejectSubjectRequestDto request, CancellationToken ct);

    /// <summary>Delivers the access export of a verified access case.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome with the export.</returns>
    Task<HttpOutcome<GetSubjectAccessExportDto>> DeliverExport(Guid caseId, CancellationToken ct);

    /// <summary>Requests the erasure of a verified erasure case.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> RequestErasure(Guid caseId, CancellationToken ct);

    /// <summary>Approves and carries out a pending erasure.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> ApproveErasure(Guid caseId, CancellationToken ct);
}
