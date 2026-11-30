using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Opens a case for a known customer and records the opening in the disposition history; resending the same request
/// succeeds without a second case.
/// </summary>
public sealed class OpenSubjectRequestCommandHandler(
    ISubjectRequestCaseStore cases,
    ICustomerStore customers,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OpenSubjectRequestCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(OpenSubjectRequestCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var input = command.Input;
        if (!SubjectRequestMappings.TryParseKind(input.Kind, out var kind))
        {
            return SubjectRequestErrors.Invalid("kind");
        }

        var opened = SubjectRequestCase.Open(
            input.Id, kind, input.SubjectCustomerId, input.CaseReference, input.ReceivedAt, command.ActorId, clock.GetUtcNow());
        if (opened.IsFailure)
        {
            return opened.ConvertError();
        }

        var existing = await cases.GetById(input.Id, ct);
        if (existing is not null)
        {
            return existing.Kind == kind && existing.SubjectCustomerId == input.SubjectCustomerId
                && string.Equals(existing.CaseReference, input.CaseReference, StringComparison.Ordinal)
                ? Result.Ok()
                : SubjectRequestErrors.StateConflict();
        }

        if (await customers.GetById(input.SubjectCustomerId, ct) is null)
        {
            return SubjectRequestErrors.SubjectNotFound();
        }

        cases.Add(opened.Value);
        SubjectRequestHistoryRecords.Record(history, opened.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
