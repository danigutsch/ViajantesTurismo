using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Appends a completeness watermark after the domain checks that it is settled and does not move backwards.</summary>
public sealed class RecordDocumentDispositionWatermarkCommandHandler(
    IDocumentDispositionHistoryStore history,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RecordDocumentDispositionWatermarkCommand, Result<DocumentDispositionWatermark>>
{
    /// <summary>Saves and returns the watermark, or the validation or regression failure that saves nothing.</summary>
    public async ValueTask<Result<DocumentDispositionWatermark>> Handle(RecordDocumentDispositionWatermarkCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var previous = await history.FindLatestWatermark(ct);
        var watermark = DocumentDispositionWatermark.Advance(command.CompleteThrough, previous, command.RecordedBy, timeProvider.GetUtcNow());
        if (watermark.IsFailure)
        {
            return watermark;
        }

        history.Add(watermark.Value);
        await unitOfWork.SaveEntities(ct);
        return watermark;
    }
}
