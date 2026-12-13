using System.Security.Cryptography;
using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentProtectedStatePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(InstructionSnapshotTamper.MissingState)]
    [InlineData(InstructionSnapshotTamper.UnsupportedSchemaVersion)]
    [InlineData(InstructionSnapshotTamper.OtherDocument)]
    [InlineData(InstructionSnapshotTamper.OtherRevision)]
    [InlineData(InstructionSnapshotTamper.MissingTerms)]
    [InlineData(InstructionSnapshotTamper.MissingRecipient)]
    [InlineData(InstructionSnapshotTamper.TermsForOtherBooking)]
    [InlineData(InstructionSnapshotTamper.TermsForOtherAccount)]
    [InlineData(InstructionSnapshotTamper.TermsForOtherAccountRevision)]
    [InlineData(InstructionSnapshotTamper.RowAtOtherRevision)]
    [InlineData(InstructionSnapshotTamper.BlankCreator)]
    [InlineData(InstructionSnapshotTamper.OverlongCreator)]
    [InlineData(InstructionSnapshotTamper.CreatedAtDiffersFromTerms)]
    [InlineData(InstructionSnapshotTamper.CreatedAtDiffersFromDocument)]
    [InlineData(InstructionSnapshotTamper.InvalidTerms)]
    [InlineData(InstructionSnapshotTamper.InvalidRecipient)]
    [InlineData(InstructionSnapshotTamper.RecipientInOtherCurrency)]
    public async Task An_instruction_snapshot_that_disagrees_with_its_stored_sources_is_refused(InstructionSnapshotTamper tamper)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion: false);
        Guid documentId;
        await using (var writer = scenario.Open())
        {
            await draft.Seed(writer, ct);
            documentId = await draft.Generate(writer, ct);
        }

        await using (var intactReader = scenario.Open())
        {
            var intact = await intactReader.ReadInstructionSnapshot(documentId, ct);
            intact.ShouldNotBeNull().CreatedBy.ShouldBe(PaymentInstructionDraftScenario.Owner);
            await InstructionSnapshotTampering.Apply(intactReader, documentId, tamper, ct);
        }

        await using var reader = scenario.Open();

        // Act
        Func<Task> read = () => reader.ReadInstructionSnapshot(documentId, ct);

        // Assert
        _ = await read.ShouldThrow<CryptographicException>();
    }

    [Fact]
    public async Task An_unknown_instruction_has_no_snapshot_document_state_or_artifact()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var unknown = Guid.CreateVersion7();

        // Act
        var snapshot = await session.ReadInstructionSnapshot(unknown, ct);
        var state = await session.ReadInstructionDocumentState(unknown, ct);
        var artifact = await session.ReadInstructionArtifact(unknown, ct);

        // Assert
        snapshot.ShouldBeNull();
        state.ShouldBeNull();
        artifact.ShouldBeNull();
    }

    [Fact]
    public async Task A_generated_instruction_reports_its_lineage_version_and_has_no_artifact_before_finalization()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion: false);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);
        var documentId = await draft.Generate(session, ct);
        var read = await session.Instructions.GetById(documentId, ct);

        // Act
        var state = await session.ReadInstructionDocumentState(documentId, ct);
        var artifact = await session.ReadInstructionArtifact(documentId, ct);

        // Assert
        var (version, isRetired) = state.ShouldNotBeNull();
        version.ShouldBe(read.ShouldNotBeNull().DocumentVersion);
        isRetired.ShouldBeFalse();
        artifact.ShouldBeNull();
    }

    [Theory]
    [InlineData(PaymentAccountTamper.InvalidState)]
    [InlineData(PaymentAccountTamper.OtherAccount)]
    [InlineData(PaymentAccountTamper.RowAtOtherVersion)]
    [InlineData(PaymentAccountTamper.RowAtOtherRevision)]
    [InlineData(PaymentAccountTamper.RowWithOtherStatus)]
    public async Task A_payment_account_whose_protected_state_disagrees_with_its_row_is_refused(PaymentAccountTamper tamper)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban(
            "Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", scenario.Clock.GetUtcNow()).Value;
        await using (var writer = scenario.Open())
        {
            await writer.Migrate(ct);
            await writer.SeedAccount(account, ct);
            var intact = await writer.Accounts.GetById(account.Id, ct);
            intact.ShouldNotBeNull().Id.ShouldBe(account.Id);
            await PaymentAccountTampering.Apply(writer, account.Id, tamper, ct);
        }

        await using var reader = scenario.Open();

        // Act
        Func<Task> read = () => reader.Accounts.GetById(account.Id, ct);

        // Assert
        _ = await read.ShouldThrow<CryptographicException>();
    }

    [Theory]
    [InlineData(FinancialHistoryTamper.InvalidState)]
    [InlineData(FinancialHistoryTamper.OtherBooking)]
    [InlineData(FinancialHistoryTamper.RowAtOtherVersion)]
    public async Task A_financial_history_whose_protected_state_disagrees_with_its_row_is_refused(FinancialHistoryTamper tamper)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var (bookingId, _, _) = await scenario.SeedCustomerCredit(ct);
        await using (var writer = scenario.Open())
        {
            var intact = await writer.Financials.GetByBookingId(bookingId, ct);
            intact.ShouldNotBeNull().BookingId.ShouldBe(bookingId);
            await FinancialHistoryTampering.Apply(writer, bookingId, tamper, ct);
        }

        await using var reader = scenario.Open();

        // Act
        Func<Task> read = () => reader.Financials.GetByBookingId(bookingId, ct);

        // Assert
        _ = await read.ShouldThrow<CryptographicException>();
    }

    [Theory]
    [InlineData(PixKeyType.Cpf, "52998224725", PixKeyTypeDto.Cpf)]
    [InlineData(PixKeyType.Cnpj, "11222333000181", PixKeyTypeDto.Cnpj)]
    [InlineData(PixKeyType.Phone, "+5511999999999", PixKeyTypeDto.Phone)]
    [InlineData(PixKeyType.Email, "pix@example.test", PixKeyTypeDto.Email)]
    [InlineData(PixKeyType.Evp, "00000000-0000-4000-8000-000000000001", PixKeyTypeDto.Evp)]
    public async Task Sensitive_account_details_reveal_the_pix_key_with_its_selected_type(
        PixKeyType keyType, string key, PixKeyTypeDto expectedType)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var account = PaymentAccount.Create(
            Guid.CreateVersion7(),
            "Pix recipient", PaymentRecipientDetails.CreatePix("Recipient", keyType, key).Value, "owner", scenario.Clock.GetUtcNow()).Value;
        await using (var writer = scenario.Open())
        {
            await writer.Migrate(ct);
            await writer.SeedAccount(account, ct);
        }

        await using var reader = scenario.Open();

        // Act
        var details = await reader.Accounts.GetSensitiveDetails(account.Id, "admin", ct);

        // Assert
        var recipient = details.ShouldNotBeNull().Recipient;
        recipient.PixKeyType.ShouldBe(expectedType);
        recipient.PixKey.ShouldBe(key);
        recipient.SettlementCurrency.ShouldBe("BRL");
        recipient.Iban.ShouldBeNull();
    }

    [Fact]
    public async Task Sensitive_account_details_reveal_the_stored_us_bank_account()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var usBank = new UsBankAccountState(
            "000123456789", UsAccountType.Savings, "021000021", "026009593", "CHASUS33", "Example Bank",
            new PaymentAddressState("270 Park Avenue", "New York", "NY", "10017", "US"),
            new PaymentAddressState("Rua Augusta 100", "Lisboa", null, "1100-053", "PT"));
        var account = PaymentAccount.Create(
            Guid.CreateVersion7(), "Dollar account", PaymentRecipientDetails.CreateUsBank("Recipient", usBank).Value, "owner", scenario.Clock.GetUtcNow()).Value;
        await using (var writer = scenario.Open())
        {
            await writer.Migrate(ct);
            await writer.SeedAccount(account, ct);
        }

        await using var reader = scenario.Open();

        // Act
        var details = await reader.Accounts.GetSensitiveDetails(account.Id, "admin", ct);

        // Assert
        var found = details.ShouldNotBeNull();
        found.Account.MaskedIdentifier.ShouldBe("…6789");
        found.Recipient.Kind.ShouldBe(PaymentAccountKindDto.UsBank);
        found.Recipient.SettlementCurrency.ShouldBe("USD");
        found.Recipient.AccountNumber.ShouldBeNull();
        found.Recipient.UsBankAccount.ShouldBe(new UsBankAccountDto
        {
            AccountNumber = "000123456789",
            AccountType = UsAccountTypeDto.Savings,
            AchRoutingNumber = "021000021",
            WireRoutingNumber = "026009593",
            Bic = "CHASUS33",
            BankName = "Example Bank",
            BankAddress = new PaymentAddressDto { Street = "270 Park Avenue", City = "New York", State = "NY", PostalCode = "10017", Country = "US" },
            RecipientAddress = new PaymentAddressDto { Street = "Rua Augusta 100", City = "Lisboa", PostalCode = "1100-053", Country = "PT" }
        });
    }

    [Fact]
    public async Task An_unknown_account_has_no_summary_and_its_sensitive_read_leaves_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var unknown = Guid.CreateVersion7();

        // Act
        var summary = await session.Accounts.GetById(unknown, ct);
        var details = await session.Accounts.GetSensitiveDetails(unknown, "admin", ct);

        // Assert
        summary.ShouldBeNull();
        details.ShouldBeNull();
        var audits = await session.AuditCount(ct);
        audits.ShouldBe(0);
    }
}
