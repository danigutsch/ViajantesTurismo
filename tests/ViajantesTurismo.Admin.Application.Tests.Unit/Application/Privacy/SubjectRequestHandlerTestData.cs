using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

/// <summary>Builds synthetic requests and prepared cases for the data-subject request handler tests.</summary>
internal static class SubjectRequestHandlerTestData
{
    /// <summary>Creates an open request.</summary>
    public static CreateSubjectRequestDto CreateInput(Guid caseId, Guid customerId, string kind) => new()
    {
        Id = caseId,
        Kind = kind,
        SubjectCustomerId = customerId,
        CaseReference = "case-0001",
        ReceivedAt = SubjectRequestTestData.Now.AddDays(-1),
    };

    /// <summary>Creates an identity verification.</summary>
    public static VerifySubjectIdentityDto VerifyInput() => new()
    {
        Method = ContractConstants.SubjectVerificationKnownContactChannel,
        VerificationReference = "evidence-0001",
    };

    /// <summary>Opens and verifies a case for the harness customer.</summary>
    public static async Task<Guid> VerifiedCase(SubjectRequestHarness harness, string kind, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(harness);
        var caseId = Guid.CreateVersion7();
        var opened = await harness.Open.Handle(
            new OpenSubjectRequestCommand(CreateInput(caseId, harness.Customer.Id, kind), SubjectRequestTestData.AdminId), ct);
        var verified = await harness.Verify.Handle(new VerifySubjectIdentityCommand(caseId, VerifyInput(), SubjectRequestTestData.AdminId), ct);
        if (opened.IsFailure || verified.IsFailure)
        {
            throw new InvalidOperationException("The synthetic case could not be prepared.");
        }

        return caseId;
    }

    /// <summary>Places a hold on a lineage in the harness hold store.</summary>
    public static Hold PlaceHold(SubjectRequestHarness harness, Guid lineageId)
    {
        ArgumentNullException.ThrowIfNull(harness);
        var now = harness.Clock.GetUtcNow();
        var hold = Hold.Place(
            Guid.CreateVersion7(), DocumentHoldScopes.ForLineage(lineageId), HoldBasis.LegalClaim, "purpose-1", "authority-1", SubjectRequestTestData.AdminId, now, now, now.AddDays(30));
        harness.Holds.Holds.Add(hold);
        return hold;
    }
}
