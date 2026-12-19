using ViajantesTurismo.Admin.Api.Tests.Api.Operations;
using ViajantesTurismo.Admin.Api.Tests.Api.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Builds requests to the Admin operations that record who acted, with a valid body for each route.</summary>
internal static class ActorRequestCase
{
    private const string Reason = "Confirmed by the operator.";

    /// <summary>Creates the request, replacing each <c>{id}</c> of the template with the identifier.</summary>
    public static HttpRequestMessage Create(string method, string template, Guid id)
    {
        ArgumentNullException.ThrowIfNull(template);
        return new HttpRequestMessage(new HttpMethod(method), new Uri(template.Replace("{id}", id.ToString(), StringComparison.Ordinal), UriKind.Relative))
        {
            Content = Body(template, id)
        };
    }

    private static JsonContent? Body(string template, Guid id) => template switch
    {
        "/api/v1/staff" => JsonContent.Create(new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno", Role = StaffRoleDto.Admin }),
        "/api/v1/staff/{id}/deactivate" => JsonContent.Create(new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.Other }),
        "/api/v1/privacy/subject-requests" => JsonContent.Create(SubjectRequestApiTestData.Open(id, Guid.CreateVersion7(), "Access")),
        "/api/v1/privacy/subject-requests/{id}/identity-verification" => JsonContent.Create(SubjectRequestApiTestData.Verify()),
        "/api/v1/privacy/subject-requests/{id}/rejection" => JsonContent.Create(new RejectSubjectRequestDto { ReasonCode = "identity-not-confirmed" }),
        "/api/v1/operations/disposition-history/watermarks" => JsonContent.Create(
            new CreateDocumentDispositionWatermarkDto { CompleteThrough = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero) }),
        "/api/v1/operations/document-maintenance/drafts/trigger" => JsonContent.Create(
            new CreateDocumentMaintenanceControlDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = Reason }),
        "/api/v1/operations/branding-recovery/begin" => JsonContent.Create(
            new CreateBrandingProjectionRecoveryDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = Reason }),
        "/api/v1/operations/branding-recovery/reseed-authorization" => JsonContent.Create(new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = Reason,
            IncidentReference = "INC-2026-11-28",
            ExpectedSourceEpoch = Guid.CreateVersion7(),
            ExpectedSourceRevision = 4,
            EventId = Guid.CreateVersion7(),
            TargetSourceEpoch = Guid.CreateVersion7(),
            TargetSourceRevision = 1,
        }),
        not null when template.StartsWith("/api/v1/operations/messaging/", StringComparison.Ordinal) =>
            JsonContent.Create(MessagingOperationsFixtures.Confirmed()),
        _ => null
    };
}
