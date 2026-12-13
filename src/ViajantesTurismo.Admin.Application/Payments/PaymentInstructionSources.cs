using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Groups the document, its revision and the protected snapshot used to render payment instructions.</summary>
/// <param name="Document">The payment instruction document.</param>
/// <param name="Revision">The revision being decided on or rendered.</param>
/// <param name="Snapshot">Protected payment instruction snapshot.</param>
internal sealed record PaymentInstructionSources(TravelDocument Document, DocumentRevision Revision, PaymentInstructionSnapshot Snapshot)
{
    public override string ToString() => "PaymentInstructionSources [redacted]";
}
