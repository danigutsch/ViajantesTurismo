using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the member of the add-staff-member form. No endpoint updates a member.</summary>
internal sealed class StaffMemberRecord(IStaffDirectoryApiClient staff) : ICreatedRecord<CreateStaffMemberDto>
{
    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateStaffMemberDto request, CancellationToken ct) => await staff.Register(request, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<CreateStaffMemberDto>> ReadStored(CreateStaffMemberDto request, CancellationToken ct)
    {
        var outcome = await staff.Read(ct);
        return outcome.Find(directory => directory.Members.Where(member => member.Id == request.Id).Select(stored => ToRequest(stored, request)).FirstOrDefault());
    }

    /// <inheritdoc />
    public bool AreSame(CreateStaffMemberDto first, CreateStaffMemberDto second) => first == second;

    private static CreateStaffMemberDto ToRequest(GetStaffMemberDto stored, CreateStaffMemberDto request) => new()
    {
        Id = stored.Id,
        SubjectId = stored.SubjectId,
        DisplayName = stored.DisplayName,
        Role = stored.Role,
        RoleConfirmed = request.RoleConfirmed
    };
}
