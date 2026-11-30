using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Verifies the identity of a case's requester and audits the method without the evidence.</summary>
public sealed class VerifySubjectIdentityCommandHandler(
    ISubjectRequestCaseStore cases,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<VerifySubjectIdentityCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(VerifySubjectIdentityCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subjectCase = await cases.GetById(command.CaseId, ct);
        if (subjectCase is null)
        {
            return SubjectRequestErrors.CaseNotFound();
        }

        if (!SubjectRequestMappings.TryParseMethod(command.Input.Method, out var method))
        {
            return SubjectRequestErrors.Invalid("method");
        }

        var verified = subjectCase.VerifyIdentity(method, command.Input.VerificationReference, command.ActorId, clock.GetUtcNow());
        if (verified.IsFailure)
        {
            return verified;
        }

        SubjectRequestHistoryRecords.Record(history, subjectCase);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
