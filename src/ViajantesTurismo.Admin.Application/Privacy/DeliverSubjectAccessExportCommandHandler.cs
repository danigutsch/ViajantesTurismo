using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Delivers the access export of a verified access case, with the profile, bookings and documents of the subject, and audits every delivery.</summary>
public sealed class DeliverSubjectAccessExportCommandHandler(
    ISubjectRequestCaseStore cases,
    ISubjectRecordStore records,
    ICustomerStore customers,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<DeliverSubjectAccessExportCommand, Result<GetSubjectAccessExportDto>>
{
    /// <inheritdoc />
    public async ValueTask<Result<GetSubjectAccessExportDto>> Handle(DeliverSubjectAccessExportCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subjectCase = await cases.GetById(command.CaseId, ct);
        if (subjectCase is null)
        {
            return SubjectRequestErrors.CaseNotFound().ConvertError<GetSubjectAccessExportDto>();
        }

        var allowed = subjectCase.EnsureCanExport();
        if (allowed.IsFailure)
        {
            return allowed.ConvertError<GetSubjectAccessExportDto>();
        }

        var now = clock.GetUtcNow();
        var inventory = await records.Locate(subjectCase.SubjectCustomerId, ct);
        var customer = await customers.GetById(subjectCase.SubjectCustomerId, ct);
        var delivered = subjectCase.RecordAccessExport(command.ActorId, now);
        if (delivered.IsFailure)
        {
            return delivered.ConvertError<GetSubjectAccessExportDto>();
        }

        SubjectRequestHistoryRecords.Record(history, subjectCase);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok(SubjectRequestMappings.ToExport(subjectCase.Id, inventory, customer, now));
    }
}
