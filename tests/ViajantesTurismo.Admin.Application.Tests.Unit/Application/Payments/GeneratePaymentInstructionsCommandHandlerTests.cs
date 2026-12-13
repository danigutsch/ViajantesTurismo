using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects instruction generation: frozen terms come only from current approved sources and nothing is stored on rejection.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class GeneratePaymentInstructionsCommandHandlerTests
{
    [Fact]
    public async Task Generates_a_draft_instruction_with_a_frozen_snapshot_and_a_generation_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var command = new GeneratePaymentInstructionsCommand(
            scenario.BookingId, null, scenario.GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var document = scenario.Documents.AddedDocuments.ShouldHaveSingleItem();
        document.BookingId.ShouldBe(scenario.BookingId);
        document.RequiresPaymentInstructionWorkflow.ShouldBeTrue();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        revision.Id.ShouldBe(result.Value);
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        var snapshot = await scenario.Snapshot(result.Value, ct);
        snapshot.Terms.ObligationAmount.ShouldBe(100m);
        snapshot.Terms.SettlementAmount.ShouldBe(100m);
        snapshot.Terms.AccountId.ShouldBe(account.Id);
        snapshot.Terms.AccountRevisionId.ShouldBe(account.Current.Id);
        snapshot.Terms.Reference.ShouldStartWith("VT-", StringComparison.Ordinal);
        snapshot.CreatedBy.ShouldBe("owner");
        snapshot.CreatedAt.ShouldBe(PaymentScenario.Now);
        var audit = scenario.Instructions.Audits.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
        audit.Reason.ShouldBe(FinancialReason.InstructionGenerated);
        audit.DocumentId.ShouldBe(result.Value);
        audit.Revision.ShouldBe(1);
        audit.ActorId.ShouldBe("owner");
        audit.SelfApproved.ShouldBeFalse();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
        scenario.Tours.RequiredUnchanged.ShouldHaveSingleItem().ShouldBeSameAs(scenario.Payments.Tour.Bookings[0]);
        scenario.Accounts.RequiredUnchanged.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Fact]
    public async Task The_draft_content_carries_branding_and_the_traveler_but_no_financial_payload()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();

        // Act
        var documentId = await scenario.GenerateEuroInstruction(ct);

        // Assert
        var document = scenario.Document(documentId);
        var content = scenario.Revision(documentId).Content;
        var snapshot = await scenario.Snapshot(documentId, ct);
        content.Branding.ShouldNotBeNull().BrandName.ShouldBe("Viajantes");
        document.GetFacts(documentId).ShouldNotBeNull().TravelerCustomerIds.ShouldBe(scenario.Payments.Tour.GetBookingTravelerCustomerIds(scenario.BookingId));
        var field = content.Sections.ShouldHaveSingleItem().Fields.ShouldHaveSingleItem();
        field.Id.ShouldBe("payment-instructions");
        field.RenderedValue.ShouldNotContain(snapshot.Terms.Reference, StringComparison.Ordinal);
        field.RenderedValue.ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_request_without_an_installment_list_is_rejected_before_anything_is_claimed()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var input = scenario.GenerateInput(account, [installment.Id]) with
        {
            InstallmentIds = null!
        };
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, null, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installments"]);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.IdempotencyStore.CompletedCount.ShouldBe(0);
    }

    [Fact]
    public async Task An_unknown_booking_has_no_instruction_source()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var command = new GeneratePaymentInstructionsCommand(
            Guid.CreateVersion7(), null, scenario.GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_recipient_account_has_no_instruction_source()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var input = scenario.GenerateInput(account, [installment.Id]) with
        {
            AccountId = Guid.CreateVersion7()
        };
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, null, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public async Task Stale_financial_or_account_versions_are_rejected_as_changed(long historyVersionOffset, long accountVersionOffset)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var current = scenario.GenerateInput(account, [installment.Id]);
        var input = current with
        {
            ExpectedVersion = current.ExpectedVersion - historyVersionOffset,
            ExpectedAccountVersion = current.ExpectedAccountVersion - accountVersionOffset
        };
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, null, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_booking_without_any_financial_terms_cannot_be_instructed()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var input = new GeneratePaymentInstructionsDto
        {
            ExpectedVersion = 0,
            AccountId = account.Id,
            ExpectedAccountVersion = account.Version,
            InstallmentIds = [Guid.CreateVersion7()]
        };
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, null, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
    }

    [Fact]
    public async Task Generation_fails_closed_while_branding_is_not_available()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Branding.Current = null;
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var command = new GeneratePaymentInstructionsCommand(
            scenario.BookingId, null, scenario.GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Generation_without_an_authenticated_actor_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var command = new GeneratePaymentInstructionsCommand(
            scenario.BookingId, null, scenario.GenerateInput(account, [installment.Id]), " ", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unverified_recipient_account_cannot_be_instructed()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddDraftAccount();
        var command = new GeneratePaymentInstructionsCommand(
            scenario.BookingId, null, scenario.GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_first_generation_is_refused_until_the_current_revision_is_explicitly_regenerated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var command = new GeneratePaymentInstructionsCommand(
            scenario.BookingId, null, scenario.GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Documents.AddedDocuments.ShouldHaveSingleItem().Lineage.Revisions.ShouldHaveSingleItem();
        scenario.Instructions.Audits.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_first_generation_must_not_claim_a_document_version()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var input = scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: 1);
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, null, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["documentVersion"]);
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
    }

    [Fact]
    public async Task Regeneration_adds_a_new_revision_to_the_same_lineage_with_its_own_snapshot()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var first = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var input = scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: scenario.DocumentVersion(first));
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, first, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBe(first);
        scenario.Documents.AddedDocuments.ShouldHaveSingleItem().Lineage.Revisions.Count.ShouldBe(2);
        scenario.Revision(result.Value).Number.ShouldBe(2);
        var regenerated = await scenario.Snapshot(result.Value, ct);
        var original = await scenario.Snapshot(first, ct);
        regenerated.Revision.ShouldBe(2);
        regenerated.Terms.Reference.ShouldNotBe(original.Terms.Reference);
        var ids = await scenario.Instructions.GetDocumentIds(scenario.BookingId, ct);
        ids.ShouldBe([result.Value, first]);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Generated).ShouldBe(2);
    }

    [Fact]
    public async Task Regeneration_against_a_stale_document_version_is_rejected_as_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var first = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var input = scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: scenario.DocumentVersion(first) + 1);
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, first, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Document(first).Lineage.Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Regeneration_cannot_replace_a_document_that_is_not_a_payment_instruction()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var contract = TravelDocumentBuilder.Create(createdAt: PaymentScenario.Now);
        var contractRevision = contract.Latest();
        scenario.Documents.Add(contract);
        var input = scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: 0);
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, contractRevision.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Instructions.Audits.ShouldBeEmpty();
    }
}
