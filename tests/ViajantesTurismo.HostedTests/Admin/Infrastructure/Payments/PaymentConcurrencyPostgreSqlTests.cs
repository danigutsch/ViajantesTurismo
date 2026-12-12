using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using System.Text;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentConcurrencyPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Concurrent_receipts_from_the_same_financial_revision_commit_only_one_mutation()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var (BookingId, ReceiptId, InstallmentId) = await scenario.SeedCustomerCredit(ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        var history = await first.Financials.GetByBookingId(BookingId, ct);
        history.ShouldNotBeNull();
        var input = new CreateBookingReceiptDto
        {
            ExpectedVersion = history.Version,
            SettlementCurrency = "EUR",
            Gross = 100m,
            Fees = 0m,
            PaymentDate = new DateOnly(2030, 1, 5),
            SettledAt = scenario.Clock.GetUtcNow(),
            Method = PaymentMethodDto.BankTransfer,
            Reference = "receipt-race",
            ProposedAllocations = [new InstallmentAllocationDto { TargetId = InstallmentId, EuroAmount = 100m }]
        };
        var one = new RecordBookingReceiptCommand(BookingId, input, "first", IdempotencyKey.From("record-first"));
        var two = new RecordBookingReceiptCommand(BookingId, input, "second", IdempotencyKey.From("record-second"));
        await using var blocker = scenario.Open();
        await using var heldBooking = await blocker.HoldBooking(BookingId, ct);

        // Act
        var firstReceipt = first.Send(one, ct).AsTask();
        var secondReceipt = second.Send(two, ct).AsTask();
        await scenario.WaitForPaymentContention(ct);
        var firstQueued = !firstReceipt.IsCompleted;
        var secondQueued = !secondReceipt.IsCompleted;
        await heldBooking.RollbackAsync(ct);
        var results = await Task.WhenAll(firstReceipt, secondReceipt);

        // Assert
        firstQueued.ShouldBeTrue();
        secondQueued.ShouldBeTrue();
        results.Count(result => result.IsSuccess).ShouldBe(1);
        results.Count(result => result.IsFailure).ShouldBe(1);
        var current = await first.Financials.GetByBookingId(BookingId, ct);
        current.ShouldNotBeNull();
        current.Version.ShouldBe(history.Version + 1);
        current.Receipts.Count.ShouldBe(history.Receipts.Count + 1);
        current.OutstandingEuro.ShouldBe(history.OutstandingEuro);
        var rejected = results[0].IsFailure ? one : two;

        // Act
        var resubmitted = await second.Send(rejected with
        {
            Input = input with
            {
                ExpectedVersion = current.Version
            }
        }, ct);

        // Assert
        resubmitted.IsSuccess.ShouldBeTrue();
        var afterResubmission = await first.Financials.GetByBookingId(BookingId, ct);
        afterResubmission.ShouldNotBeNull();
        afterResubmission.Receipts.Count.ShouldBe(history.Receipts.Count + 2);
    }

    [Fact]
    public async Task Concurrent_duplicate_commands_commit_one_encrypted_account_and_one_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        await first.Migrate(ct);
        var command = new CreatePaymentAccountCommand(new CreatePaymentAccountDto
        {
            Label = "EUR",
            Recipient = new PaymentRecipientDto
            {
                Kind = PaymentAccountKindDto.Iban,
                SettlementCurrency = "EUR",
                RecipientName = "Recipient",
                Iban = "DE89370400440532013000",
                Bic = "COBADEFFXXX"
            }
        }, "owner", IdempotencyKey.From("same-command"));

        // Act
        var results = await Task.WhenAll(first.Send(command, ct).AsTask(), second.Send(command, ct).AsTask());

        // Assert
        results.All(result => result.IsSuccess).ShouldBeTrue();
        results[0].Value.ShouldBe(results[1].Value);
        var assertionTarget1 = await first.AccountCount(ct);
        assertionTarget1.ShouldBe(1);
        var assertionTarget2 = await first.AuditCount(ct);
        assertionTarget2.ShouldBe(1);
        var ciphertext = await first.AccountCiphertext(results[0].Value, ct);
        Encoding.UTF8.GetString(ciphertext).ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
        var mismatch = command with
        {
            Input = command.Input with
            {
                Label = "changed input"
            }
        };
        var rejected = await second.Send(mismatch, ct);
        rejected.IsFailure.ShouldBeTrue();
        var assertionTarget3 = await first.AccountCount(ct);
        assertionTarget3.ShouldBe(1);
    }

    [Fact]
    public async Task Two_admins_cannot_verify_and_retire_the_same_account_revision_concurrently()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        await first.Migrate(ct);
        var now = scenario.Clock.GetUtcNow();
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "first", now).Value;
        await first.SeedAccount(account, ct);
        var verify = new VerifyPaymentAccountCommand(account.Id, new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Confirmed = true,
            IndependentCheckAttested = true,
            Method = PaymentAccountVerificationMethodDto.BankStatement,
            CheckedAt = now
        }, "second", IdempotencyKey.From("verify"));
        var retire = new RetirePaymentAccountCommand(account.Id, new RetirePaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Confirmed = true,
            Reason = PaymentAccountReasonDto.NoLongerUsed
        }, "first", IdempotencyKey.From("retire"));

        // Act
        var results = await Task.WhenAll(first.Send(verify, ct).AsTask(), second.Send(retire, ct).AsTask());

        // Assert
        results.Count(result => result.IsSuccess).ShouldBe(1);
        results.Count(result => result.IsFailure).ShouldBe(1);
        var current = await first.Accounts.GetById(account.Id, ct);
        current.ShouldNotBeNull();
        current.Version.ShouldBe(account.Version + 1);
        var assertionTarget4 = await first.AuditCount(ct);
        assertionTarget4.ShouldBe(2);
    }
    [Fact]
    public async Task Concurrent_allocations_cannot_overallocate_the_same_outstanding_installment()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var (BookingId, ReceiptId, InstallmentId) = await scenario.SeedCustomerCredit(ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        var history = await first.Financials.GetByBookingId(BookingId, ct);
        history.ShouldNotBeNull();
        var input = new AllocatePaymentCreditDto
        {
            ExpectedVersion = history.Version,
            Confirmed = true,
            Reason = FinancialReasonDto.AllocationSelected,
            Allocations = [new InstallmentAllocationDto { TargetId = InstallmentId, EuroAmount = 100m }]
        };
        var one = new AllocateBookingPaymentCommand(BookingId, ReceiptId, input, "first", IdempotencyKey.From("allocate-first"));
        var two = new AllocateBookingPaymentCommand(BookingId, ReceiptId, input, "second", IdempotencyKey.From("allocate-second"));

        // Act
        var results = await Task.WhenAll(first.Send(one, ct).AsTask(), second.Send(two, ct).AsTask());

        // Assert
        results.Count(result => result.IsSuccess).ShouldBe(1);
        results.Count(result => result.IsFailure).ShouldBe(1);
        var current = await first.Financials.GetByBookingId(BookingId, ct);
        current.ShouldNotBeNull();
        current.OutstandingEuro.ShouldBe(0m);
        current.Allocations.Sum(item => item.ActiveEuroCredit).ShouldBe(100m);
        current.UnallocatedEuroCredit.ShouldBe(20m);
    }

    [Fact]
    public async Task Concurrent_refund_approvals_cannot_return_the_same_customer_credit_twice()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var (BookingId, ReceiptId, InstallmentId) = await scenario.SeedCustomerCredit(ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        var history = await first.Financials.GetByBookingId(BookingId, ct);
        history.ShouldNotBeNull();
        var input = new CreatePaymentRefundDto
        {
            ExpectedVersion = history.Version,
            OriginalCashBasis = 120m,
            EuroCreditReversed = 120m,
            EuroCashPayable = 120m,
            ActualSettlement = 120m,
            Reference = "already-performed",
            PerformedAt = scenario.Clock.GetUtcNow(),
            ReversedAllocations = []
        };
        var draftOne = await first.Send(new DraftBookingPaymentRefundCommand(BookingId, ReceiptId, input, "first", IdempotencyKey.From("refund-draft-one")), ct);
        draftOne.IsSuccess.ShouldBeTrue();
        var refreshed = await first.Financials.GetByBookingId(BookingId, ct);
        refreshed.ShouldNotBeNull();
        var draftTwo = await second.Send(new DraftBookingPaymentRefundCommand(BookingId, ReceiptId,
            input with
            {
                ExpectedVersion = refreshed.Version,
                Reference = "second-performed"
            }, "second", IdempotencyKey.From("refund-draft-two")), ct);
        draftTwo.IsSuccess.ShouldBeTrue();
        var latest = await first.Financials.GetByBookingId(BookingId, ct);
        latest.ShouldNotBeNull();
        var approval = new ApproveFinancialRecordDto { ExpectedVersion = latest.Version, Confirmed = true, Reason = FinancialReasonDto.RefundPerformed };

        // Act
        var results = await Task.WhenAll(first.Send(new ApproveBookingPaymentRefundCommand(BookingId, draftOne.Value, approval, "first", IdempotencyKey.From("refund-approve-one")), ct).AsTask(),
            second.Send(new ApproveBookingPaymentRefundCommand(BookingId, draftTwo.Value, approval, "second", IdempotencyKey.From("refund-approve-two")), ct).AsTask());

        // Assert
        results.Count(result => result.IsSuccess).ShouldBe(1);
        results.Count(result => result.IsFailure).ShouldBe(1);
        var current = await first.Financials.GetByBookingId(BookingId, ct);
        current.ShouldNotBeNull();
        current.Refunds.Count(item => item.Approval.ApprovedAt is not null).ShouldBe(1);
        current.Receipts.ShouldHaveSingleItem().RefundableCashBasis.ShouldBe(0m);
        current.UnallocatedEuroCredit.ShouldBe(0m);
    }
    [Fact]
    public async Task Rejected_mutation_rolls_back_idempotency_ownership_and_creates_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var now = scenario.Clock.GetUtcNow();
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", now).Value;
        await session.SeedAccount(account, ct);
        var input = new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Confirmed = false,
            IndependentCheckAttested = true,
            CheckedAt = now,
            Method = PaymentAccountVerificationMethodDto.BankStatement
        };

        // Act
        var rejected = await session.Send(new VerifyPaymentAccountCommand(account.Id, input, "owner", IdempotencyKey.From("rollback-proof")), ct);
        var accepted = await session.Send(new VerifyPaymentAccountCommand(account.Id, input with
        {
            Confirmed = true
        }, "owner", IdempotencyKey.From("rollback-proof")), ct);

        // Assert
        rejected.IsFailure.ShouldBeTrue();
        accepted.IsSuccess.ShouldBeTrue();
        var assertionTarget5 = await session.AuditCount(ct);
        assertionTarget5.ShouldBe(2);
        var current = await session.Accounts.GetById(account.Id, ct);
        current.ShouldNotBeNull();
        current.Version.ShouldBe(account.Version + 1);
        current.SelfApproved.ShouldBeTrue();
    }
    [Fact]
    public async Task Account_retirement_serializes_with_instruction_generation_and_blocks_further_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var (BookingId, ReceiptId, InstallmentId) = await scenario.SeedCustomerCredit(ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        var now = scenario.Clock.GetUtcNow();
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", now).Value;
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        await first.SeedAccount(account, ct);
        var history = await first.Financials.GetByBookingId(BookingId, ct);
        history.ShouldNotBeNull();
        var input = new GeneratePaymentInstructionsDto
        {
            ExpectedVersion = history.Version,
            AccountId = account.Id,
            ExpectedAccountVersion = account.Version,
            QuoteId = null,
            InstallmentIds = [InstallmentId]
        };

        // Act
        var generation = first.Send(new GeneratePaymentInstructionsCommand(BookingId, null, input, "first", IdempotencyKey.From("generation-race")), ct).AsTask();
        var retirement = second.Send(new RetirePaymentAccountCommand(account.Id,
            new RetirePaymentAccountDto { ExpectedVersion = account.Version, Confirmed = true, Reason = PaymentAccountReasonDto.NoLongerUsed }, "second", IdempotencyKey.From("retirement-race")), ct).AsTask();
        await Task.WhenAll(generation, retirement);

        // Assert
        var retirementResult = await retirement;
        var generationResult = await generation;
        retirementResult.IsSuccess.ShouldBeTrue();
        var retired = await second.Accounts.GetById(account.Id, ct);
        retired.ShouldNotBeNull();
        retired.Status.ShouldBe(PaymentAccountStatusDto.Inactive);
        if (generationResult.IsSuccess)
        {
            var instruction = await first.Instructions.GetById(generationResult.Value, ct);
            instruction.ShouldNotBeNull();
            instruction.Eligible.ShouldBeFalse();
            var approval = await first.Instructions.Change(instruction.Document.Id,
                new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = instruction.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionApproved }, "first", IdempotencyKey.From("approve-retired-source"), PaymentInstructionAuditOperation.Approved, ct);
            approval.IsFailure.ShouldBeTrue();
        }
        var blocked = await first.Send(new GeneratePaymentInstructionsCommand(BookingId, null,
            input with
            {
                ExpectedAccountVersion = retired.Version
            }, "first", IdempotencyKey.From("generation-after-retirement")), ct);
        blocked.IsFailure.ShouldBeTrue();
    }
}
