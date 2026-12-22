using SharedKernel.DocumentWorkflow;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>The lifecycle status of an instruction revision and the number of saves at the moment it was captured.</summary>
/// <param name="Status">The lifecycle status of the revision.</param>
/// <param name="Saves">The number of saves the unit of work had counted.</param>
internal sealed record PaymentInstructionLifecycleBaseline(DocumentLifecycleStatus Status, int Saves);
