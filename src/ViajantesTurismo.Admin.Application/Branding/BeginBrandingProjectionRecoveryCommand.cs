using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Fences the Admin Branding projection for recovery as one confirmed and audited Admin action.</summary>
/// <param name="Input">The confirmation, request identifier and reason.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record BeginBrandingProjectionRecoveryCommand(
    CreateBrandingProjectionRecoveryDto Input,
    string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [BrandingRecoveryTransactionLock.Name];

    /// <inheritdoc />
    public override string ToString() => "BeginBrandingProjectionRecoveryCommand [redacted]";
}
