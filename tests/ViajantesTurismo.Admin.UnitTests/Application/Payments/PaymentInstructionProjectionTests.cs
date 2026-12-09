using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.UnitTests.Infrastructure;
using ViajantesTurismo.Admin.UnitTests.PaymentAccounts;

namespace ViajantesTurismo.Admin.UnitTests.Application.Payments;

/// <summary>Protects the instruction read model: masked recipient, frozen terms, live eligibility, approval and review summaries.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionProjectionTests
{
    [Fact]
    public async Task An_unapproved_instruction_is_projected_with_frozen_terms_a_masked_recipient_and_no_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, ct);

        // Assert
        var dto = projected.ShouldNotBeNull();
        dto.Document.Id.ShouldBe(documentId);
        dto.DocumentVersion.ShouldBe(scenario.DocumentVersion(documentId));
        dto.AccountId.ShouldBe(account.Id);
        dto.AccountRevisionId.ShouldBe(account.Current.Id);
        dto.MaskedRecipient.ShouldBe(account.Current.Recipient.MaskedIdentifier);
        dto.MaskedRecipient.ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
        dto.Eligible.ShouldBeTrue();
        dto.EuroAmount.ShouldBe(100m);
        dto.SettlementAmount.ShouldBe(100m);
        dto.SettlementCurrency.ShouldBe("EUR");
        dto.PaymentReference.ShouldBe(snapshot.Terms.Reference);
        dto.QuoteExpiresAt.ShouldBeNull();
        dto.Approval.CreatedBy.ShouldBe("owner");
        dto.Approval.CreatedAt.ShouldBe(PaymentScenario.Now);
        dto.Approval.ApprovedBy.ShouldBeNull();
        dto.Approval.ApprovedAt.ShouldBeNull();
        dto.Approval.ApprovalReason.ShouldBeNull();
        dto.Approval.SelfApproved.ShouldBeFalse();
        dto.Reviews.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_approved_instruction_is_projected_with_who_approved_it_and_the_staffing_at_the_time(bool latestReviewOnly)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, latestReviewOnly, ct);

        // Assert
        var approval = projected.ShouldNotBeNull().Approval;
        approval.ApprovedBy.ShouldBe("owner");
        approval.ApprovedAt.ShouldBe(PaymentScenario.Now);
        approval.ApprovalReason.ShouldBe(FinancialReasonDto.InstructionApproved);
        approval.SelfApproved.ShouldBeTrue();
        approval.ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task Every_review_is_projected_in_recorded_order_unless_only_the_latest_is_requested()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var version = scenario.DocumentVersion(documentId);
        var requested = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = version, ChangesRequested = true };
        var accepted = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = version, ChangesRequested = false };
        (await scenario.Workflow.Review(documentId, requested, "reviewer", PaymentApplicationInputs.Key(), ct)).IsSuccess.ShouldBeTrue();
        (await scenario.Workflow.Review(documentId, accepted, "auditor", PaymentApplicationInputs.Key(), ct)).IsSuccess.ShouldBeTrue();

        // Act
        var full = await scenario.Workflow.GetById(documentId, ct);
        var latest = await scenario.Workflow.GetById(documentId, latestReviewOnly: true, ct);
        var page = await scenario.Workflow.GetReviewPage(documentId, page: 2, pageSize: 1, ct);

        // Assert
        var reviews = full.ShouldNotBeNull().Reviews;
        reviews.Select(review => review.ReviewerId).ShouldBe(["reviewer", "auditor"]);
        reviews.Select(review => review.ChangesRequested).ShouldBe([true, false]);
        reviews[0].TargetId.ShouldBe(documentId);
        reviews[0].TargetRevision.ShouldBe(1);
        reviews[0].ReviewedAt.ShouldBe(PaymentScenario.Now);
        var last = latest.ShouldNotBeNull().Reviews.ShouldHaveSingleItem();
        last.ReviewerId.ShouldBe("auditor");
        last.ChangesRequested.ShouldBeFalse();
        var reviewPage = page.ShouldNotBeNull();
        reviewPage.Total.ShouldBe(2);
        reviewPage.Page.ShouldBe(2);
        reviewPage.PageSize.ShouldBe(1);
        reviewPage.Items.ShouldHaveSingleItem().ReviewerId.ShouldBe("auditor");
    }

    [Fact]
    public async Task An_instruction_without_reviews_projects_none_even_when_only_the_latest_is_requested()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, latestReviewOnly: true, ct);

        // Assert
        var dto = projected.ShouldNotBeNull();
        dto.Reviews.ShouldBeEmpty();
        dto.Approval.ApprovedBy.ShouldBeNull();
    }

    [Fact]
    public async Task An_instruction_stops_being_eligible_once_its_recipient_account_is_retired()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        PaymentApplicationScenario.Retire(account);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, ct);

        // Assert
        projected.ShouldNotBeNull().Eligible.ShouldBeFalse();
    }

    [Fact]
    public async Task A_voided_instruction_is_projected_as_ineligible_even_though_its_sources_are_unchanged()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var voided = await scenario.Workflow.Change(documentId, scenario.Change(documentId, FinancialReasonDto.InstructionVoided), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Voided, ct);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, ct);

        // Assert
        voided.IsSuccess.ShouldBeTrue();
        projected.ShouldNotBeNull().Eligible.ShouldBeFalse();
    }

    [Fact]
    public async Task Unknown_instructions_have_no_projection_and_no_review_page()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var unknown = Guid.CreateVersion7();

        // Act
        var projected = await scenario.Workflow.GetById(unknown, ct);
        var reviews = await scenario.Workflow.GetReviewPage(unknown, page: 1, pageSize: 10, ct);
        var listed = await scenario.Workflow.ListForBooking(scenario.BookingId, ct);

        // Assert
        projected.ShouldBeNull();
        reviews.ShouldBeNull();
        listed.ShouldBeEmpty();
    }

    [Fact]
    public async Task Revisions_are_listed_newest_first_and_paged_with_the_total()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var first = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var regenerate = new GeneratePaymentInstructionsCommand(scenario.BookingId, first,
            scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: scenario.DocumentVersion(first)), "owner", PaymentApplicationInputs.Key());
        var second = (await scenario.GenerateHandler().Handle(regenerate, ct)).Value;

        // Act
        var listed = await scenario.Workflow.ListForBooking(scenario.BookingId, ct);
        var page = await scenario.Workflow.ListPageForBooking(scenario.BookingId, page: 2, pageSize: 1, ct);

        // Assert
        listed.Select(item => item.Document.Id).ShouldBe([second, first]);
        page.Total.ShouldBe(2);
        page.Page.ShouldBe(2);
        page.PageSize.ShouldBe(1);
        page.Items.ShouldHaveSingleItem().Document.Id.ShouldBe(first);
    }

    [Fact]
    public async Task A_revision_whose_document_projection_is_missing_is_left_out_of_the_listing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        scenario.Queries.Unprojected.Add(documentId);

        // Act
        var projected = await scenario.Workflow.GetById(documentId, ct);
        var listed = await scenario.Workflow.ListForBooking(scenario.BookingId, ct);

        // Assert
        projected.ShouldBeNull();
        listed.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_snapshot_and_its_loaded_sources_never_print_recipient_or_financial_details()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var snapshot = await scenario.Snapshot(documentId, ct);
        var sources = new PaymentInstructionSources(scenario.Lineage(documentId), scenario.Document(documentId), snapshot);

        // Act
        var snapshotText = snapshot.ToString();
        var sourcesText = sources.ToString();

        // Assert
        snapshotText.ShouldBe("PaymentInstructionSnapshot [redacted]");
        sourcesText.ShouldBe("PaymentInstructionSources [redacted]");
    }
}
