using System.Reflection;
using SharedKernel.BuildingBlocks;
using SharedKernel.DocumentRendering;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentInstructionPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Instruction_snapshot_survives_restart_with_submicrosecond_timestamps_and_self_approval(bool brl)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        scenario.Clock.CurrentInstant = scenario.Clock.CurrentInstant.AddTicks(7);
        var now = scenario.Clock.GetUtcNow();
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var installment = PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var schedule = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", now).Value;
        tour.ApproveBookingPaymentSchedule(booking.Id, booking.FinancialHistory?.Version ?? 0, schedule,
            FinancialApproval.Create("owner", now, FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        Guid? quoteId = null;
        if (brl)
        {
            quoteId = tour.DraftBookingPaymentQuote(booking.Id, booking.FinancialHistory?.Version ?? 0,
                AgreedFxQuote.Create(Currency.Brl, 5.55555555m, "recipient", "agreed-bank-reference", now, now.AddHours(1), now).Value, false, "owner", now).Value;
            tour.ApproveBookingPaymentQuote(booking.Id, booking.FinancialHistory?.Version ?? 0, quoteId.Value,
                FinancialApproval.Create("owner", now, FinancialReason.QuoteAgreed, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        }
        var recipient = brl ? PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, "payment@example.test").Value
            : PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "Recipient", recipient, "owner", now).Value;
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        Guid documentId;
        await using (var first = scenario.Open())
        {
            await first.Migrate(ct);
            await first.Seed(tour, ct);
            await first.SeedAccount(account, ct);
            var generated = await first.Send(new GeneratePaymentInstructionsCommand(booking.Id, null,
                new GeneratePaymentInstructionsDto
                {
                    ExpectedVersion = booking.FinancialHistory?.Version ?? 0,
                    AccountId = account.Id,
                    ExpectedAccountVersion = account.Version,
                    QuoteId = quoteId,
                    InstallmentIds = [installment.Id]
                }, "owner", IdempotencyKey.From("instruction-generate")), ct);
            generated.IsSuccess.ShouldBeTrue();
            documentId = generated.Value;
        }

        // Act
        await using var restarted = scenario.Open();
        var instruction = await restarted.Instructions.GetById(documentId, ct);

        // Assert
        instruction.ShouldNotBeNull();
        instruction.Approval.CreatedAt.ShouldBe(now);
        instruction.Eligible.ShouldBeTrue();
        var approved = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = instruction.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionApproved }, "owner", IdempotencyKey.From("instruction-approve"), PaymentInstructionAuditOperation.Approved, ct);
        approved.IsSuccess.ShouldBeTrue();
        var current = await restarted.Instructions.GetById(documentId, ct);
        current.ShouldNotBeNull();
        current.Approval.SelfApproved.ShouldBeTrue();
        var replay = await restarted.Send(new GeneratePaymentInstructionsCommand(booking.Id, null,
            new GeneratePaymentInstructionsDto
            {
                ExpectedVersion = booking.FinancialHistory?.Version ?? 0,
                AccountId = account.Id,
                ExpectedAccountVersion = account.Version,
                QuoteId = quoteId,
                InstallmentIds = [installment.Id]
            }, "owner", IdempotencyKey.From("instruction-generate")), ct);
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.ShouldBe(documentId);
        var duplicateGeneration = await restarted.Send(new GeneratePaymentInstructionsCommand(booking.Id, null,
            new GeneratePaymentInstructionsDto
            {
                ExpectedVersion = booking.FinancialHistory?.Version ?? 0,
                AccountId = account.Id,
                ExpectedAccountVersion = account.Version,
                QuoteId = quoteId,
                InstallmentIds = [installment.Id]
            }, "owner", IdempotencyKey.From("different-generation-key")), ct);
        duplicateGeneration.IsFailure.ShouldBeTrue();
        var review = await restarted.Instructions.Review(documentId,
            new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = current.DocumentVersion, ChangesRequested = true },
            "reviewer", IdempotencyKey.From("instruction-review"), ct);
        review.IsSuccess.ShouldBeTrue();
        var reviewed = await restarted.Instructions.GetById(documentId, ct);
        reviewed.ShouldNotBeNull();
        reviewed.Reviews.ShouldHaveSingleItem().ReviewerId.ShouldBe("reviewer");
        reviewed.Approval.ApprovedBy.ShouldBe("owner");

        var withdrawal = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = reviewed.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.ApprovalWithdrawn },
            "owner", IdempotencyKey.From("instruction-withdraw"), PaymentInstructionAuditOperation.ApprovalWithdrawn, ct);
        withdrawal.IsSuccess.ShouldBeTrue();
        var withdrawn = await restarted.Instructions.GetById(documentId, ct);
        withdrawn.ShouldNotBeNull();
        withdrawn.Document.Status.ShouldBe(DocumentStatusDto.ChangesRequested);
        var finalizationAfterWithdrawal = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = withdrawn.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionFinalized },
            "owner", IdempotencyKey.From("instruction-finalize-withdrawn"), PaymentInstructionAuditOperation.Finalized, ct);
        finalizationAfterWithdrawal.IsFailure.ShouldBeTrue();
        var reapproval = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = withdrawn.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionApproved },
            "owner", IdempotencyKey.From("instruction-reapprove"), PaymentInstructionAuditOperation.Approved, ct);
        reapproval.IsSuccess.ShouldBeTrue();
        var reapproved = await restarted.Instructions.GetById(documentId, ct);
        reapproved.ShouldNotBeNull();
        var reviewAfterReapproval = await restarted.Instructions.Review(documentId,
            new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = reapproved.DocumentVersion, ChangesRequested = false },
            "reviewer", IdempotencyKey.From("instruction-review-after-reapproval"), ct);
        reviewAfterReapproval.IsSuccess.ShouldBeTrue();
        var reviewedAgain = await restarted.Instructions.GetById(documentId, ct);
        reviewedAgain.ShouldNotBeNull().DocumentVersion.ShouldBe(reapproved.DocumentVersion + 1);
        var finalized = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = reviewedAgain.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionFinalized }, "owner", IdempotencyKey.From("instruction-finalize"), PaymentInstructionAuditOperation.Finalized, ct);
        finalized.IsSuccess.ShouldBeTrue();
        var (recordedFinalization, sealedSha256) = await restarted.ReadRecordedFinalization(documentId, ct);
        recordedFinalization.ContentSha256.ShouldBe(sealedSha256.ShouldNotBeNull());
        recordedFinalization.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        var beforeDownload = await restarted.Instructions.GetById(documentId, ct);
        var downloaded = await restarted.Instructions.Download(documentId, "owner", ct);
        downloaded.IsSuccess.ShouldBeTrue();
        var afterDownload = await restarted.Instructions.GetById(documentId, ct);
        afterDownload.ShouldNotBeNull().DocumentVersion.ShouldBe(beforeDownload.ShouldNotBeNull().DocumentVersion);
        var provenance = await restarted.ReadArtifactProvenance(documentId, ct);
        var engineVersion = typeof(HtmlDocumentRenderer).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        provenance.RendererVersion.ShouldNotBeNull().ShouldContain(engineVersion.ShouldNotBeNull(), StringComparison.Ordinal);
        provenance.ContentType.ShouldBe("text/html; charset=utf-8");
        provenance.RetentionPolicy.ShouldBe("DOC-RET-1.0");
        provenance.RetentionExpiresAt.ShouldBeNull();
        var html = global::System.Text.Encoding.UTF8.GetString(downloaded.Value.Content.Span);
        html.ShouldContain(brl ? "payment@example.test" : "DE89370400440532013000", StringComparison.Ordinal);
        html.ShouldContain("100", StringComparison.Ordinal);
        if (brl)
        {
            scenario.Clock.CurrentInstant = now.AddHours(1).AddTicks(-1);
            scenario.Clock.AutoAdvance = TimeSpan.FromTicks(1);
            var crossedExpiry = await restarted.Instructions.Download(documentId, "owner", ct);
            crossedExpiry.IsFailure.ShouldBeTrue();
            scenario.Clock.AutoAdvance = TimeSpan.Zero;
        }
        if (brl)
        {
            var beforeReceipt = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeReceipt.ShouldNotBeNull();
            var receipt = await restarted.Send(new RecordBookingReceiptCommand(booking.Id,
                new CreateBookingReceiptDto
                {
                    ExpectedVersion = beforeReceipt.Version,
                    SettlementCurrency = "BRL",
                    Gross = 555.56m,
                    Fees = 0m,
                    PaymentDate = new DateOnly(2030, 1, 5),
                    SettledAt = now,
                    Method = PaymentMethodDto.BankTransfer,
                    Reference = current.PaymentReference,
                    ProposedAllocations = [new InstallmentAllocationDto { TargetId = installment.Id, Amount = 100m }]
                }, "owner", IdempotencyKey.From("brl-receipt")), ct);
            receipt.IsSuccess.ShouldBeTrue();
            var beforeReconciliation = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeReconciliation.ShouldNotBeNull();
            beforeReconciliation.Outstanding.ShouldBe(100m);
            var reconciliation = await restarted.Send(new DraftBookingReceiptReconciliationCommand(booking.Id, receipt.Value,
                new CreateReceiptReconciliationDto
                {
                    ExpectedVersion = beforeReconciliation.Version,
                    Credit = 100m,
                    QuoteId = quoteId,
                    InstructionId = documentId,
                    Allocations = [new InstallmentAllocationDto { TargetId = installment.Id, Amount = 100m }]
                }, "owner", IdempotencyKey.From("brl-reconciliation")), ct);
            reconciliation.IsSuccess.ShouldBeTrue();
            var beforeApproval = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeApproval.ShouldNotBeNull();
            var exact = await restarted.Send(new ApproveBookingReceiptReconciliationCommand(booking.Id, reconciliation.Value,
                new ApproveFinancialRecordDto { ExpectedVersion = beforeApproval.Version, Confirmed = true, Reason = FinancialReasonDto.ExactReceipt }, "owner", IdempotencyKey.From("brl-exact")), ct);
            exact.IsSuccess.ShouldBeTrue();
            var paid = await restarted.Financials.GetByBookingId(booking.Id, ct);
            paid.ShouldNotBeNull();
            paid.Outstanding.ShouldBe(0m);
            var refundAgreedAt = scenario.Clock.GetUtcNow();
            var refundQuote = await restarted.Send(new DraftBookingPaymentQuoteCommand(booking.Id,
                new CreatePaymentQuoteDto
                {
                    SettlementCurrency = "BRL",
                    ExpectedVersion = paid.Version,
                    Rate = 6m,
                    Source = "recipient",
                    Reference = "new refund agreement",
                    ForRefund = true,
                    AgreedAt = refundAgreedAt,
                    ExpiresAt = refundAgreedAt.AddHours(1)
                }, "owner", IdempotencyKey.From("brl-refund-quote")), ct);
            refundQuote.IsSuccess.ShouldBeTrue();
            var beforeQuoteApproval = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeQuoteApproval.ShouldNotBeNull();
            var quoteApproved = await restarted.Send(new ApproveBookingPaymentQuoteCommand(booking.Id, refundQuote.Value,
                new ApproveFinancialRecordDto { ExpectedVersion = beforeQuoteApproval.Version, Confirmed = true, Reason = FinancialReasonDto.QuoteAgreed }, "owner", IdempotencyKey.From("brl-refund-quote-approved")), ct);
            quoteApproved.IsSuccess.ShouldBeTrue();
            var beforeRefund = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeRefund.ShouldNotBeNull();
            var refund = await restarted.Send(new DraftBookingPaymentRefundCommand(booking.Id, receipt.Value,
                new CreatePaymentRefundDto
                {
                    ExpectedVersion = beforeRefund.Version,
                    OriginalCashBasis = 555.56m,
                    CreditReversed = 100m,
                    AmountPayable = 100m,
                    ActualSettlement = 600m,
                    RefundQuoteId = refundQuote.Value,
                    Reference = "already performed refund",
                    PerformedAt = refundAgreedAt,
                    ReversedAllocations = [new InstallmentAllocationDto { TargetId = beforeRefund.Allocations.ShouldHaveSingleItem().Id, Amount = 100m }]
                }, "owner", IdempotencyKey.From("brl-refund")), ct);
            refund.IsSuccess.ShouldBeTrue();
            var beforeRefundApproval = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeRefundApproval.ShouldNotBeNull();
            var refundApproved = await restarted.Send(new ApproveBookingPaymentRefundCommand(booking.Id, refund.Value,
                new ApproveFinancialRecordDto { ExpectedVersion = beforeRefundApproval.Version, Confirmed = true, Reason = FinancialReasonDto.RefundPerformed }, "owner", IdempotencyKey.From("brl-refund-approved")), ct);
            refundApproved.IsSuccess.ShouldBeTrue();
            var refunded = await restarted.Financials.GetByBookingId(booking.Id, ct);
            refunded.ShouldNotBeNull();
            refunded.Outstanding.ShouldBe(100m);
            refunded.Refunds.ShouldHaveSingleItem().ActualSettlement.ShouldBe(600m);
            refunded.Refunds.ShouldHaveSingleItem().FxDifference.ShouldBe(44.44m);
        }
        if (!brl)
        {
            scenario.Clock.CurrentInstant = now.AddDays(6);
            var beforeReceipt = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeReceipt.ShouldNotBeNull();
            var receipt = await restarted.Send(new RecordBookingReceiptCommand(booking.Id,
                new CreateBookingReceiptDto
                {
                    ExpectedVersion = beforeReceipt.Version,
                    SettlementCurrency = "EUR",
                    Gross = 100m,
                    Fees = 0m,
                    PaymentDate = new DateOnly(2030, 1, 5),
                    SettledAt = scenario.Clock.GetUtcNow(),
                    Method = PaymentMethodDto.BankTransfer,
                    Reference = current.PaymentReference,
                    ProposedAllocations = [new InstallmentAllocationDto { TargetId = installment.Id, Amount = 100m }]
                }, "owner", IdempotencyKey.From("late-receipt")), ct);
            receipt.IsSuccess.ShouldBeTrue();
            var beforeReconciliation = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeReconciliation.ShouldNotBeNull();
            var reconciliation = await restarted.Send(new DraftBookingReceiptReconciliationCommand(booking.Id, receipt.Value,
                new CreateReceiptReconciliationDto
                {
                    ExpectedVersion = beforeReconciliation.Version,
                    Credit = 100m,
                    QuoteId = null,
                    InstructionId = documentId,
                    Allocations = [new InstallmentAllocationDto { TargetId = installment.Id, Amount = 100m }]
                }, "owner", IdempotencyKey.From("late-reconciliation")), ct);
            reconciliation.IsSuccess.ShouldBeTrue();
            var beforeApproval = await restarted.Financials.GetByBookingId(booking.Id, ct);
            beforeApproval.ShouldNotBeNull();
            var exact = await restarted.Send(new ApproveBookingReceiptReconciliationCommand(booking.Id, reconciliation.Value,
                new ApproveFinancialRecordDto { ExpectedVersion = beforeApproval.Version, Confirmed = true, Reason = FinancialReasonDto.ExactReceipt }, "owner", IdempotencyKey.From("incorrect-exact")), ct);
            exact.IsFailure.ShouldBeTrue();
            var late = await restarted.Send(new ApproveBookingReceiptReconciliationCommand(booking.Id, reconciliation.Value,
                new ApproveFinancialRecordDto { ExpectedVersion = beforeApproval.Version, Confirmed = true, Reason = FinancialReasonDto.LateReceipt }, "owner", IdempotencyKey.From("explicit-late")), ct);
            late.IsSuccess.ShouldBeTrue();
        }
        var retirement = await restarted.Send(new RetirePaymentAccountCommand(account.Id,
            new RetirePaymentAccountDto { ExpectedVersion = account.Version, Confirmed = true, Reason = PaymentAccountReasonDto.NoLongerUsed }, "owner", IdempotencyKey.From("retire-after-download")), ct);
        retirement.IsSuccess.ShouldBeTrue();
        var auditCountBeforeBlockedDownload = await restarted.AuditCount(ct);
        var blocked = await restarted.Instructions.Download(documentId, "owner", ct);
        var auditCountAfterBlockedDownload = await restarted.AuditCount(ct);
        var instructionAudits = await restarted.ReadInstructionAudits(documentId, ct);
        blocked.IsFailure.ShouldBeTrue();
        auditCountAfterBlockedDownload.ShouldBe(auditCountBeforeBlockedDownload + 1);
        instructionAudits.Count(item => item.Operation == PaymentInstructionAuditOperation.Downloaded).ShouldBe(1);
        instructionAudits[^1].Operation.ShouldBe(PaymentInstructionAuditOperation.DownloadRejected);
        instructionAudits[^1].ActorId.ShouldBe("owner");
        var beforeVoid = await restarted.Instructions.GetById(documentId, ct);
        var retired = await restarted.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto
            {
                ExpectedDocumentVersion = beforeVoid.ShouldNotBeNull().DocumentVersion,
                Confirmed = true,
                Reason = brl ? FinancialReasonDto.ApprovalWithdrawn : FinancialReasonDto.InstructionVoided
            },
            "owner", IdempotencyKey.From("instruction-retire"),
            brl ? PaymentInstructionAuditOperation.ApprovalWithdrawn : PaymentInstructionAuditOperation.Voided, ct);
        retired.IsSuccess.ShouldBeTrue();
        var recordedVoid = await restarted.ReadRecordedVoid(documentId, ct);
        recordedVoid.ReasonCode.ShouldBe(brl ? "ApprovalWithdrawn" : "AdministrativeVoid");
        recordedVoid.ActorId.ShouldBeNull();
    }

    [Fact]
    public async Task With_two_active_members_the_creator_approves_instructions_only_after_another_member_accepts_a_review()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var now = scenario.Clock.GetUtcNow();
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var installment = PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var schedule = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", now).Value;
        tour.ApproveBookingPaymentSchedule(booking.Id, booking.FinancialHistory?.Version ?? 0, schedule,
            FinancialApproval.Create("owner", now, FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "Recipient", recipient, "owner", now).Value;
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        await using var session = scenario.Open();
        await session.Migrate(ct);
        await session.Seed(tour, ct);
        await session.SeedAccount(account, ct);
        await session.SeedStaff(["owner", "reviewer"], now, ct);
        var generated = await session.Send(new GeneratePaymentInstructionsCommand(booking.Id, null,
            new GeneratePaymentInstructionsDto
            {
                ExpectedVersion = booking.FinancialHistory?.Version ?? 0,
                AccountId = account.Id,
                ExpectedAccountVersion = account.Version,
                InstallmentIds = [installment.Id]
            }, "owner", IdempotencyKey.From("two-member-generate")), ct);
        generated.IsSuccess.ShouldBeTrue();
        var documentId = generated.Value;
        var generatedInstruction = await session.Instructions.GetById(documentId, ct);
        var instruction = generatedInstruction.ShouldNotBeNull();
        var approval = new UpdatePaymentInstructionsDto
        {
            ExpectedDocumentVersion = instruction.DocumentVersion,
            Confirmed = true,
            Reason = FinancialReasonDto.InstructionApproved
        };

        // Act
        var unreviewed = await session.Instructions.Change(documentId, approval, "owner",
            IdempotencyKey.From("two-member-approve-unreviewed"), PaymentInstructionAuditOperation.Approved, ct);
        var review = await session.Instructions.Review(documentId,
            new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = instruction.DocumentVersion, ChangesRequested = false },
            "reviewer", IdempotencyKey.From("two-member-review"), ct);
        var reviewedInstruction = await session.Instructions.GetById(documentId, ct);
        var reviewedApproval = approval with
        {
            ExpectedDocumentVersion = reviewedInstruction.ShouldNotBeNull().DocumentVersion
        };
        var reviewed = await session.Instructions.Change(documentId, reviewedApproval, "owner",
            IdempotencyKey.From("two-member-approve-reviewed"), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        unreviewed.Status.ShouldBe(ResultStatus.Conflict);
        review.IsSuccess.ShouldBeTrue();
        reviewed.IsSuccess.ShouldBeTrue();
        var approvedInstruction = await session.Instructions.GetById(documentId, ct);
        var current = approvedInstruction.ShouldNotBeNull();
        current.Document.Status.ShouldBe(DocumentStatusDto.Approved);
        current.Approval.ApprovedBy.ShouldBe("owner");
        current.Approval.SelfApproved.ShouldBeTrue();
        current.Approval.ActiveStaffCount.ShouldBe(2);
        var acceptedReview = current.Reviews.ShouldHaveSingleItem();
        acceptedReview.ReviewerId.ShouldBe("reviewer");
        acceptedReview.ChangesRequested.ShouldBeFalse();
        var audits = await session.ReadInstructionAudits(documentId, ct);
        var approved = audits
            .Where(item => item.Operation == PaymentInstructionAuditOperation.Approved).ShouldHaveSingleItem();
        approved.ActorId.ShouldBe("owner");
        approved.SelfApproved.ShouldBeTrue();
        approved.ActiveStaffCount.ShouldBe(2);
    }
}
