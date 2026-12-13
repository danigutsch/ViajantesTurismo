using SharedKernel.Mediator.Transactions;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectRequestCommandDeclarationTests
{
    [Fact]
    public void Every_case_command_serializes_on_the_lock_of_its_case()
    {
        // Arrange
        var caseId = Guid.CreateVersion7();
        var input = SubjectRequestHandlerTestData.CreateInput(caseId, Guid.CreateVersion7(), "Access");
        ITransactionLockDeclaration[] commands =
        [
            new OpenSubjectRequestCommand(input, "admin-1"),
            new VerifySubjectIdentityCommand(caseId, SubjectRequestHandlerTestData.VerifyInput(), "admin-1"),
            new RejectSubjectRequestCommand(caseId, new RejectSubjectRequestDto { ReasonCode = "withdrawn" }, "admin-1"),
            new DeliverSubjectAccessExportCommand(caseId, "admin-1"),
            new RequestSubjectErasureCommand(caseId, "admin-1"),
            new ApproveSubjectErasureCommand(caseId, "admin-1"),
        ];

        // Act
        var locks = commands.Select(command => command.TransactionLocks.ShouldHaveSingleItem()).Distinct().ToArray();

        // Assert
        locks.ShouldBe([$"privacy-subject-request:{caseId:N}"]);
        locks[0].ShouldBe(SubjectRequestLock.For(caseId));
    }

    [Fact]
    public void Commands_and_request_bodies_never_print_references_codes_or_the_subject()
    {
        // Arrange
        var caseId = Guid.CreateVersion7();
        var input = SubjectRequestHandlerTestData.CreateInput(caseId, Guid.CreateVersion7(), "Erasure");
        var verify = SubjectRequestHandlerTestData.VerifyInput();
        var reject = new RejectSubjectRequestDto { ReasonCode = "withdrawn" };

        // Act
        string[] printed =
        [
            new OpenSubjectRequestCommand(input, "admin-1").ToString(),
            new VerifySubjectIdentityCommand(caseId, verify, "admin-1").ToString(),
            new RejectSubjectRequestCommand(caseId, reject, "admin-1").ToString(),
            input.ToString(),
            verify.ToString(),
            reject.ToString(),
        ];

        // Assert
        printed.ShouldBe(
        [
            "OpenSubjectRequestCommand [redacted]",
            "VerifySubjectIdentityCommand [redacted]",
            "RejectSubjectRequestCommand [redacted]",
            "CreateSubjectRequestDto [redacted]",
            "VerifySubjectIdentityDto [redacted]",
            "RejectSubjectRequestDto [redacted]",
        ]);
    }

    [Fact]
    public void Read_models_and_exports_never_print_their_values()
    {
        // Arrange
        var export = new GetSubjectAccessExportDto
        {
            CaseId = Guid.CreateVersion7(),
            SubjectCustomerId = Guid.CreateVersion7(),
            GeneratedAt = SubjectRequestTestData.Now,
            Documents = [],
            Bookings = [],
        };

        // Act
        var printed = export.ToString();

        // Assert
        printed.ShouldBe("GetSubjectAccessExportDto [redacted]");
    }

    [Fact]
    public void The_audit_mapping_copies_only_bounded_metadata_of_a_refused_erasure()
    {
        // Arrange
        var change = new SubjectRequestChangedDomainEvent(
            Guid.CreateVersion7(), Guid.CreateVersion7(), SubjectRequestAction.ErasureRefused, SubjectRequestStatus.Refused, "admin-1", 2,
            null, SubjectRequestRefusalReason.ActiveBooking, null, null, SubjectRequestTestData.Now);

        // Act
        var record = SubjectRequestAuditTrailMappings.Map(change, SubjectRequestTestData.Now);

        // Assert
        record.Id.ShouldBe(change.AuditId);
        record.CaseId.ShouldBe(change.CaseId);
        record.Action.ShouldBe(SubjectRequestAction.ErasureRefused);
        record.Status.ShouldBe(SubjectRequestStatus.Refused);
        record.ActorId.ShouldBe("admin-1");
        record.ActiveStaffCount.ShouldBe(2);
        record.VerificationMethod.ShouldBeNull();
        record.RefusalReason.ShouldBe(SubjectRequestRefusalReason.ActiveBooking);
        record.ErasedRecordCount.ShouldBeNull();
        record.RetainedRecordCount.ShouldBeNull();
        record.OccurredAtUtc.ShouldBe(SubjectRequestTestData.Now.UtcDateTime);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("access")]
    [InlineData(null)]
    public void Kind_and_method_parsing_accepts_only_the_contract_names(string? value)
    {
        // Act
        var kind = SubjectRequestMappings.TryParseKind(value, out _);
        var method = SubjectRequestMappings.TryParseMethod(value, out _);
        var known = SubjectRequestMappings.TryParseMethod(ContractConstants.SubjectVerificationRepresentativeAuthority, out var representative);

        // Assert
        kind.ShouldBeFalse();
        method.ShouldBeFalse();
        known.ShouldBeTrue();
        representative.ShouldBe(IdentityVerificationMethod.RepresentativeAuthority);
    }
}
