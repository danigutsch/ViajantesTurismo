using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Is the case of the open-request form. No endpoint updates what a case was opened with.</summary>
internal sealed class SubjectRequestRecord(ISubjectRequestApiClient requests) : ICreatedRecord<CreateSubjectRequestDto>
{
    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateSubjectRequestDto request, CancellationToken ct) => await requests.Open(request, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<CreateSubjectRequestDto>> ReadStored(CreateSubjectRequestDto request, CancellationToken ct)
    {
        var outcome = await requests.List(ct);
        return outcome.Find(list => list.Items.Where(item => item.Id == request.Id).Select(ToRequest).FirstOrDefault());
    }

    /// <inheritdoc />
    public bool AreSame(CreateSubjectRequestDto first, CreateSubjectRequestDto second) => first == second;

    private static CreateSubjectRequestDto ToRequest(GetSubjectRequestDto stored) => new()
    {
        Id = stored.Id,
        Kind = stored.Kind,
        SubjectCustomerId = stored.SubjectCustomerId,
        CaseReference = stored.CaseReference,
        ReceivedAt = stored.ReceivedAt
    };
}
