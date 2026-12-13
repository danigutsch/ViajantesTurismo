using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class SubjectRequestCaseStoreTests
{
    [Fact]
    public async Task A_saved_case_reads_back_and_each_change_adds_one_metadata_only_audit_row()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        new SubjectRequestCaseStore(scope.DbContext).Add(subjectCase);
        await scope.DbContext.SaveEntities(ct);
        var next = await scope.LeaseNextDbContext();

        // Act
        var found = await new SubjectRequestCaseStore(next).GetById(subjectCase.Id, ct);
        var missing = await new SubjectRequestCaseStore(next).GetById(Guid.CreateVersion7(), ct);
        var audit = await next.SubjectRequestAuditRecords.OrderBy(record => record.Action).ToListAsync(ct);

        // Assert
        var read = found.ShouldNotBeNull();
        read.Status.ShouldBe(SubjectRequestStatus.Verified);
        read.CaseReference.ShouldBe("case-1");
        read.VerificationReference.ShouldBe("evidence-1");
        missing.ShouldBeNull();
        audit.Select(record => record.Action).ShouldBe([SubjectRequestAction.Opened, SubjectRequestAction.IdentityVerified]);
        audit.Select(record => (record.CaseId, record.ActorId)).Distinct().ShouldHaveSingleItem().ShouldBe((subjectCase.Id, SubjectRequestTestData.AdminId));
        audit[1].VerificationMethod.ShouldBe(IdentityVerificationMethod.KnownContactChannel);
    }
}
