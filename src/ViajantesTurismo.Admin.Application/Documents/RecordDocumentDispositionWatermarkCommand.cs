using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Records that the authoritative disposition history is verified complete up to a settled point.</summary>
/// <param name="CompleteThrough">The instant up to which every entry is known to be held.</param>
/// <param name="RecordedBy">The opaque identifier of the verifying system or person.</param>
public sealed record RecordDocumentDispositionWatermarkCommand(
    DateTimeOffset CompleteThrough,
    string RecordedBy) : ICommand<Result<DocumentDispositionWatermark>>;
