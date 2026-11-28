using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.ApiServiceTests.Privacy;

/// <summary>Builds synthetic data-subject request bodies for the endpoint tests.</summary>
internal static class SubjectRequestApiTestData
{
    /// <summary>Creates an open request.</summary>
    public static CreateSubjectRequestDto Open(Guid caseId, Guid customerId, string kind) => new()
    {
        Id = caseId,
        Kind = kind,
        SubjectCustomerId = customerId,
        CaseReference = "case-0001",
        ReceivedAt = SubjectRequestTestData.Now.AddDays(-1),
    };

    /// <summary>Creates an identity verification.</summary>
    public static VerifySubjectIdentityDto Verify() => new()
    {
        Method = ContractConstants.SubjectVerificationKnownContactChannel,
        VerificationReference = "evidence-0001",
    };
}
