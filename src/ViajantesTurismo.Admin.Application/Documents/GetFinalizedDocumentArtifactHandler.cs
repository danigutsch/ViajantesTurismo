using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Retrieves a sealed document artifact for a mediated delivery boundary.</summary>
public sealed class GetFinalizedDocumentArtifactHandler(IDocumentStore documentStore, PaymentInstructionWorkflow? paymentInstructions = null)
{
    /// <summary>Returns the artifact only when the document revision is finalized and sealed.</summary>
    public async Task<Result<FinalizedDocumentArtifact>> Handle(GetFinalizedDocumentArtifactQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var document = await documentStore.GetByDocumentId(query.DocumentId, ct);
        if (document?.Lineage.GetRevision(query.DocumentId) is not { } revision)
        {
            return DocumentErrors.DocumentNotFound().ConvertError<FinalizedDocumentArtifact>();
        }

        if (document.RequiresPaymentInstructionWorkflow)
        {
            return paymentInstructions is not null ? await paymentInstructions.Download(query.DocumentId, query.ActorId, ct)
                : DocumentErrors.FinalizedArtifactNotAvailable().ConvertError<FinalizedDocumentArtifact>();
        }
        if (revision is not { IsFinalized: true, Artifact: { } artifact })
        {
            return DocumentErrors.FinalizedArtifactNotAvailable().ConvertError<FinalizedDocumentArtifact>();
        }

        var artifactContent = await documentStore.ReadFinalizedArtifactContent(query.DocumentId, ct);
        if (artifactContent is null)
        {
            return DocumentErrors.FinalizedArtifactNotAvailable().ConvertError<FinalizedDocumentArtifact>();
        }

        return Result.Ok(new FinalizedDocumentArtifact(
            revision.Id,
            document.BookingId,
            revision.Number,
            artifactContent.Value,
            artifact.Name)
        {
            TourId = document.TourId
        });
    }
}
