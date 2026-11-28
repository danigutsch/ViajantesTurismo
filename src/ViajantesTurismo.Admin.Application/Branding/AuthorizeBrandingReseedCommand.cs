using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Authorizes the reseed event that ends Branding projection recovery as one confirmed and audited Admin action.</summary>
/// <param name="Input">The confirmation, request identifier, reasons, expected watermark and reseed identity.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record AuthorizeBrandingReseedCommand(
    CreateBrandingReseedAuthorizationDto Input,
    string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [BrandingRecoveryTransactionLock.Name];

    /// <inheritdoc />
    public override string ToString() => "AuthorizeBrandingReseedCommand [redacted]";
}
