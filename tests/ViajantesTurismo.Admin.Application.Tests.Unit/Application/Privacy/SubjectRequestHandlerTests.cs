using SharedKernel.DocumentWorkflow;
using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectRequestHandlerTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;
    private const string SecondId = SubjectRequestTestData.SecondId;

    [Fact]
    public async Task A_sole_admin_opens_verifies_and_erases_alone_keeping_finalized_artifacts()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var lineage = Guid.CreateVersion7();
        var draft = SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.InReview, null);
        var finalized = SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.Finalized, SubjectRequestTestData.Now.UtcDateTime);
        harness.Records.Link(harness.Customer.Id, draft);
        harness.Records.Link(harness.Customer.Id, finalized);
        var caseId = Guid.CreateVersion7();

        // Act
        var opened = await harness.Open.Handle(new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Erasure"), AdminId), ct);
        var verified = await harness.Verify.Handle(new VerifySubjectIdentityCommand(caseId, SubjectRequestHandlerTestData.VerifyInput(), AdminId), ct);
        var erased = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        opened.IsSuccess.ShouldBeTrue();
        verified.IsSuccess.ShouldBeTrue();
        erased.IsSuccess.ShouldBeTrue();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureRequestedBy.ShouldBe(AdminId);
        subjectCase.ErasureApprovedBy.ShouldBe(AdminId);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
        subjectCase.ErasedDraftRevisionCount.ShouldBe(1);
        subjectCase.RetainedFinalizedRevisionCount.ShouldBe(1);
        harness.Records.ErasedDocumentIds.ShouldBe([draft.DocumentId]);
        harness.Guard.CheckedScopes.ShouldHaveSingleItem().ShouldBe([DocumentHoldScopes.ForLineage(lineage)]);
        subjectCase.GetDomainEvents().OfType<SubjectRequestChangedDomainEvent>().Select(change => change.Action).ShouldBe(
        [
            SubjectRequestAction.Opened,
            SubjectRequestAction.IdentityVerified,
            SubjectRequestAction.ErasureRequested,
            SubjectRequestAction.ErasureCompleted
        ]);
    }

    [Fact]
    public async Task With_two_active_members_an_erasure_waits_and_the_requester_cannot_approve_it()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        harness.AddSecondStaffMember();
        var ct = TestContext.Current.CancellationToken;
        var draft = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null);
        harness.Records.Link(harness.Customer.Id, draft);
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var requested = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);
        var selfApproved = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        selfApproved.Status.ShouldBe(ResultStatus.Conflict);
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
        subjectCase.ErasureRequestActiveStaffCount.ShouldBe(2);
        harness.Records.ErasedDocumentIds.ShouldBeEmpty();
        harness.Guard.CheckedScopes.ShouldBeEmpty();
    }

    [Fact]
    public async Task With_two_active_members_a_different_member_approves_and_the_erasure_is_carried_out()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        harness.AddSecondStaffMember();
        var ct = TestContext.Current.CancellationToken;
        var draft = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null);
        harness.Records.Link(harness.Customer.Id, draft);
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);
        (await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct)).IsSuccess.ShouldBeTrue();

        // Act
        var approved = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(caseId, SecondId), ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureApprovedBy.ShouldBe(SecondId);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(2);
        harness.Records.ErasedDocumentIds.ShouldBe([draft.DocumentId]);
    }

    [Fact]
    public async Task An_erasure_is_refused_while_a_hold_restrains_one_of_the_subjects_lineages()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var lineage = Guid.CreateVersion7();
        var draft = SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.DraftGenerated, null);
        harness.Records.Link(harness.Customer.Id, draft);
        var hold = SubjectRequestHandlerTestData.PlaceHold(harness, lineage);
        harness.Guard.RestrainingHoldIds.Add(hold.Id);
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Refused);
        subjectCase.RefusalReason.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
        harness.Records.ErasedDocumentIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_hold_state_fails_the_erasure_without_erasing_anything()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        harness.Records.Link(harness.Customer.Id, SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null));
        harness.Guard.Failure = new DispositionHoldStateUnknownException();
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        Func<Task> erase = () => harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct).AsTask();
        var thrown = await erase.ShouldThrow<DispositionHoldStateUnknownException>();

        // Assert
        thrown.ShouldBeSameAs(harness.Guard.Failure);
        harness.Records.ErasedDocumentIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Opening_a_case_for_an_unknown_customer_is_not_found_and_stores_nothing()
    {
        // Arrange
        var harness = new SubjectRequestHarness();

        // Act
        var result = await harness.Open.Handle(
            new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(Guid.CreateVersion7(), Guid.CreateVersion7(), "Access"), AdminId),
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        harness.Cases.Cases.ShouldBeEmpty();
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Reusing_a_case_identifier_is_an_already_created_conflict_whatever_the_request_holds()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();
        var input = SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Access");

        // Act
        var first = await harness.Open.Handle(new OpenSubjectRequestCommand(input, AdminId), ct);
        var repeat = await harness.Open.Handle(new OpenSubjectRequestCommand(input, AdminId), ct);
        var reused = await harness.Open.Handle(new OpenSubjectRequestCommand(input with
        {
            Kind = "Erasure"
        }, AdminId), ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        repeat.ShouldBe(CreationErrors.AlreadyCreated());
        reused.ShouldBe(CreationErrors.AlreadyCreated());
        harness.Cases.Cases.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_unknown_kind_or_method_is_invalid()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();

        // Act
        var kind = await harness.Open.Handle(new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Portability"), AdminId), ct);
        (await harness.Open.Handle(new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Access"), AdminId), ct)).IsSuccess.ShouldBeTrue();
        var method = await harness.Verify.Handle(
            new VerifySubjectIdentityCommand(caseId, new VerifySubjectIdentityDto { Method = "Selfie", VerificationReference = "evidence-1" }, AdminId), ct);

        // Assert
        kind.Status.ShouldBe(ResultStatus.Invalid);
        method.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task The_access_export_requires_a_verified_identity_and_lists_only_the_subjects_document_metadata()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var document = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.Finalized, SubjectRequestTestData.Now.UtcDateTime);
        harness.Records.Link(harness.Customer.Id, document);
        harness.Records.Link(Guid.CreateVersion7(), SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.Finalized, null));
        var caseId = Guid.CreateVersion7();
        (await harness.Open.Handle(new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Access"), AdminId), ct)).IsSuccess.ShouldBeTrue();

        // Act
        var unverified = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, AdminId), ct);
        (await harness.Verify.Handle(new VerifySubjectIdentityCommand(caseId, SubjectRequestHandlerTestData.VerifyInput(), AdminId), ct)).IsSuccess.ShouldBeTrue();
        var export = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, AdminId), ct);

        // Assert
        unverified.Status.ShouldBe(ResultStatus.Conflict);
        export.IsSuccess.ShouldBeTrue();
        export.Value.SubjectCustomerId.ShouldBe(harness.Customer.Id);
        var exported = export.Value.Documents.ShouldHaveSingleItem();
        exported.DocumentId.ShouldBe(document.DocumentId);
        exported.Status.ShouldBe("Finalized");
        harness.Cases.Cases.ShouldHaveSingleItem().Status.ShouldBe(SubjectRequestStatus.Completed);
    }

    [Fact]
    public async Task A_rejected_case_cannot_be_fulfilled()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var rejected = await harness.Reject.Handle(new RejectSubjectRequestCommand(caseId, new RejectSubjectRequestDto { ReasonCode = "withdrawn" }, AdminId), ct);
        var erase = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        rejected.IsSuccess.ShouldBeTrue();
        erase.Status.ShouldBe(ResultStatus.Conflict);
        harness.Cases.Cases.ShouldHaveSingleItem().Status.ShouldBe(SubjectRequestStatus.Rejected);
    }

    [Fact]
    public async Task Actions_on_an_unknown_case_are_not_found()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var unknown = Guid.CreateVersion7();

        // Act
        var verify = await harness.Verify.Handle(new VerifySubjectIdentityCommand(unknown, SubjectRequestHandlerTestData.VerifyInput(), AdminId), ct);
        var export = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(unknown, AdminId), ct);
        var erase = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(unknown, AdminId), ct);
        var approve = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(unknown, AdminId), ct);

        // Assert
        verify.Status.ShouldBe(ResultStatus.NotFound);
        export.Status.ShouldBe(ResultStatus.NotFound);
        erase.Status.ShouldBe(ResultStatus.NotFound);
        approve.Status.ShouldBe(ResultStatus.NotFound);
    }
}
