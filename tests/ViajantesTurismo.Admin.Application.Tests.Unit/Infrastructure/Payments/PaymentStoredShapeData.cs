using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Payments;

/// <summary>Payment snapshots with every stored member set, and the JSON that protected payment columns hold for them.</summary>
internal static class PaymentStoredShapeData
{
    private static readonly DateTimeOffset At = new(2026, 8, 1, 12, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Due = new(2026, 9, 15);
    private static readonly FinancialApprovalState Approval = new("approver", At, FinancialReason.QuoteAgreed, 2);
    private static readonly BookingQuoteState Quote = new(Id(20), Currency.Brl, 6.25m, "bank", "quote-ref", At, At.AddDays(1), false, "creator", At, Approval);

    /// <summary>A financial history snapshot with one record in every collection.</summary>
    public static BookingFinancialState History => new(1, Id(1), Currency.Eur, 7, At,
        [new PaymentScheduleState(Id(10), 1, 100.50m, 120m, [new PaymentInstallmentState(Id(11), 100.50m, Due)], "creator", At, Approval, true)],
        [Quote],
        [new PaymentReceiptState(Id(30), Currency.Brl, 628.13m, 1.5m, Due, At, PaymentMethod.BankTransfer, "receipt-ref", "creator", At, [new PaymentSelectionState(Id(11), 100.50m)])],
        [new ReceiptReconciliationState(Id(40), Id(30), 100.50m, Id(20), Id(41), [new PaymentSelectionState(Id(11), 90m)], "creator", At, null)],
        [new PaymentAllocationState(Id(50), Id(30), Id(11), 90m, "creator", At)],
        [new PaymentAllocationReleaseState(Id(60), Id(50), 5m, Approval)],
        [new PaymentRefundState(Id(70), Id(30), 62.50m, 10m, 10m, 62.51m, 0.01m, Id(20), [new PaymentSelectionState(Id(50), 10m)], "refund-ref", At, "creator", At, null)],
        [new PaymentReceiptReversalState(Id(80), Id(30), [Id(50)], Approval)],
        [new PaymentRefundCorrectionState(Id(90), Id(70), Approval)],
        [new FinancialReviewState(Id(95), Id(10), 1, "reviewer", At, true)],
        [new FinancialApprovalWithdrawalState(Id(99), Id(20), Approval)]);

    /// <summary>The stored JSON of <see cref="History" />.</summary>
    public const string HistoryJson = """
        {
          "SchemaVersion": 1,
          "BookingId": "00000000-0000-0000-0000-000000000001",
          "Currency": "EUR",
          "Version": 7,
          "LastChangedAt": "2026-08-01T12:30:00+00:00",
          "Schedules": [
            {
              "Id": "00000000-0000-0000-0000-000000000010",
              "Number": 1,
              "Obligation": 100.50,
              "BookingPrice": 120,
              "Installments": [ { "Id": "00000000-0000-0000-0000-000000000011", "Amount": 100.50, "DueDate": "2026-09-15" } ],
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 },
              "Superseded": true
            }
          ],
          "Quotes": [
            {
              "Id": "00000000-0000-0000-0000-000000000020",
              "SettlementCurrency": "BRL",
              "Rate": 6.25,
              "Source": "bank",
              "Reference": "quote-ref",
              "AgreedAt": "2026-08-01T12:30:00+00:00",
              "ExpiresAt": "2026-08-02T12:30:00+00:00",
              "ForRefund": false,
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            }
          ],
          "Receipts": [
            {
              "Id": "00000000-0000-0000-0000-000000000030",
              "Currency": "BRL",
              "Gross": 628.13,
              "Fees": 1.5,
              "PaymentDate": "2026-09-15",
              "SettledAt": "2026-08-01T12:30:00+00:00",
              "Method": 2,
              "Reference": "receipt-ref",
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "ProposedAllocations": [ { "TargetId": "00000000-0000-0000-0000-000000000011", "Amount": 100.50 } ]
            }
          ],
          "Reconciliations": [
            {
              "Id": "00000000-0000-0000-0000-000000000040",
              "ReceiptId": "00000000-0000-0000-0000-000000000030",
              "Credit": 100.50,
              "QuoteId": "00000000-0000-0000-0000-000000000020",
              "InstructionId": "00000000-0000-0000-0000-000000000041",
              "Allocations": [ { "TargetId": "00000000-0000-0000-0000-000000000011", "Amount": 90 } ],
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "Approval": null
            }
          ],
          "Allocations": [
            {
              "Id": "00000000-0000-0000-0000-000000000050",
              "ReceiptId": "00000000-0000-0000-0000-000000000030",
              "InstallmentId": "00000000-0000-0000-0000-000000000011",
              "Amount": 90,
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00"
            }
          ],
          "Releases": [
            {
              "Id": "00000000-0000-0000-0000-000000000060",
              "AllocationId": "00000000-0000-0000-0000-000000000050",
              "Amount": 5,
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            }
          ],
          "Refunds": [
            {
              "Id": "00000000-0000-0000-0000-000000000070",
              "ReceiptId": "00000000-0000-0000-0000-000000000030",
              "OriginalCashBasis": 62.50,
              "CreditReversed": 10,
              "AmountPayable": 10,
              "ActualSettlement": 62.51,
              "FxDifference": 0.01,
              "QuoteId": "00000000-0000-0000-0000-000000000020",
              "ReversedAllocations": [ { "TargetId": "00000000-0000-0000-0000-000000000050", "Amount": 10 } ],
              "Reference": "refund-ref",
              "PerformedAt": "2026-08-01T12:30:00+00:00",
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "Approval": null
            }
          ],
          "Reversals": [
            {
              "Id": "00000000-0000-0000-0000-000000000080",
              "ReceiptId": "00000000-0000-0000-0000-000000000030",
              "AllocationIds": [ "00000000-0000-0000-0000-000000000050" ],
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            }
          ],
          "RefundCorrections": [
            {
              "Id": "00000000-0000-0000-0000-000000000090",
              "RefundId": "00000000-0000-0000-0000-000000000070",
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            }
          ],
          "Reviews": [
            {
              "Id": "00000000-0000-0000-0000-000000000095",
              "TargetId": "00000000-0000-0000-0000-000000000010",
              "TargetRevision": 1,
              "ReviewerId": "reviewer",
              "ReviewedAt": "2026-08-01T12:30:00+00:00",
              "ChangesRequested": true
            }
          ],
          "Withdrawals": [
            {
              "Id": "00000000-0000-0000-0000-000000000099",
              "TargetId": "00000000-0000-0000-0000-000000000020",
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            }
          ]
        }
        """;

    /// <summary>The address of the bank in <see cref="UsBank" />.</summary>
    public static PaymentAddressState BankAddress { get; } = new("270 Park Avenue", "New York", "NY", "10017", "US");

    /// <summary>A US bank account snapshot with every field filled except the optional state of the recipient address.</summary>
    public static UsBankAccountState UsBank
    {
        get;
    } = new("654321", UsAccountType.Savings, "021000021", "026009593", "CHASUS33", "Example Bank",
        BankAddress, new PaymentAddressState("Rua Augusta 100", "Lisboa", null, "1100-053", "PT"));

    private static readonly PaymentRecipientState Recipient = new(PaymentAccountKind.Iban, "Recipient", "DE89370400440532013000", "COBADEFFXXX",
        PixKeyType.Cpf, "pix-key", "12345678", "0001", "123456", BrazilianAccountType.Savings, "tax-id", UsBank, Currency.Eur);

    /// <summary>A payment account snapshot with one verified revision and one review.</summary>
    public static PaymentAccountState Account => new(1, Id(1), 3, "Account", PaymentAccountStatus.Verified,
        [new PaymentAccountRevisionState(Id(2), 1, Recipient, "creator", At, "verifier", At, PaymentAccountVerificationMethod.BankConfirmation, At, 2)],
        [new PaymentAccountReviewState(1, "reviewer", At, PaymentAccountReviewOutcome.Approved)]);

    /// <summary>The stored JSON of <see cref="Account" />.</summary>
    public const string AccountJson = """
        {
          "SchemaVersion": 1,
          "Id": "00000000-0000-0000-0000-000000000001",
          "Version": 3,
          "Label": "Account",
          "Status": 1,
          "Revisions": [
            {
              "Id": "00000000-0000-0000-0000-000000000002",
              "Number": 1,
              "Recipient": {
                "Kind": 1,
                "RecipientName": "Recipient",
                "Iban": "DE89370400440532013000",
                "Bic": "COBADEFFXXX",
                "PixType": 1,
                "PixKey": "pix-key",
                "Ispb": "12345678",
                "Branch": "0001",
                "AccountNumber": "123456",
                "AccountType": 3,
                "TaxId": "tax-id",
                "UsBank": {
                  "AccountNumber": "654321",
                  "AccountType": 2,
                  "AchRoutingNumber": "021000021",
                  "WireRoutingNumber": "026009593",
                  "Bic": "CHASUS33",
                  "BankName": "Example Bank",
                  "BankAddress": { "Street": "270 Park Avenue", "City": "New York", "State": "NY", "PostalCode": "10017", "Country": "US" },
                  "RecipientAddress": { "Street": "Rua Augusta 100", "City": "Lisboa", "State": null, "PostalCode": "1100-053", "Country": "PT" }
                },
                "SettlementCurrency": "EUR"
              },
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "VerifiedBy": "verifier",
              "VerifiedAt": "2026-08-01T12:30:00+00:00",
              "Method": 2,
              "CheckedAt": "2026-08-01T12:30:00+00:00",
              "VerifiedActiveStaffCount": 2
            }
          ],
          "Reviews": [ { "Revision": 1, "ReviewerId": "reviewer", "ReviewedAt": "2026-08-01T12:30:00+00:00", "Outcome": 1 } ]
        }
        """;

    /// <summary>A payment instruction snapshot settled in BRL against a frozen quote.</summary>
    public static PaymentInstructionSnapshotState Instruction => new(1, Id(1), 2,
        new PaymentInstructionTermsState(Id(3), Id(4), Id(5), Id(6), Currency.Eur, Currency.Brl, Id(20), Quote,
            [new PaymentInstructionInstallmentState(Id(11), Due, 100.50m, 628.13m, 0.01m)], 100.50m, 628.13m, "instruction-ref", At),
        Recipient, "creator", At);

    /// <summary>The stored JSON of <see cref="Instruction" />.</summary>
    public const string InstructionJson = """
        {
          "SchemaVersion": 1,
          "DocumentId": "00000000-0000-0000-0000-000000000001",
          "Revision": 2,
          "Terms": {
            "BookingId": "00000000-0000-0000-0000-000000000003",
            "ScheduleId": "00000000-0000-0000-0000-000000000004",
            "AccountId": "00000000-0000-0000-0000-000000000005",
            "AccountRevisionId": "00000000-0000-0000-0000-000000000006",
            "ObligationCurrency": "EUR",
            "SettlementCurrency": "BRL",
            "QuoteId": "00000000-0000-0000-0000-000000000020",
            "Quote": {
              "Id": "00000000-0000-0000-0000-000000000020",
              "SettlementCurrency": "BRL",
              "Rate": 6.25,
              "Source": "bank",
              "Reference": "quote-ref",
              "AgreedAt": "2026-08-01T12:30:00+00:00",
              "ExpiresAt": "2026-08-02T12:30:00+00:00",
              "ForRefund": false,
              "CreatedBy": "creator",
              "CreatedAt": "2026-08-01T12:30:00+00:00",
              "Approval": { "ActorId": "approver", "ApprovedAt": "2026-08-01T12:30:00+00:00", "Reason": 4, "ActiveStaffCount": 2 }
            },
            "Installments": [
              {
                "InstallmentId": "00000000-0000-0000-0000-000000000011",
                "DueDate": "2026-09-15",
                "ObligationAmount": 100.50,
                "SettlementAmount": 628.13,
                "RoundingAdjustment": 0.01
              }
            ],
            "ObligationAmount": 100.50,
            "SettlementAmount": 628.13,
            "Reference": "instruction-ref",
            "CreatedAt": "2026-08-01T12:30:00+00:00"
          },
          "Recipient": {
            "Kind": 1,
            "RecipientName": "Recipient",
            "Iban": "DE89370400440532013000",
            "Bic": "COBADEFFXXX",
            "PixType": 1,
            "PixKey": "pix-key",
            "Ispb": "12345678",
            "Branch": "0001",
            "AccountNumber": "123456",
            "AccountType": 3,
            "TaxId": "tax-id",
            "UsBank": {
              "AccountNumber": "654321",
              "AccountType": 2,
              "AchRoutingNumber": "021000021",
              "WireRoutingNumber": "026009593",
              "Bic": "CHASUS33",
              "BankName": "Example Bank",
              "BankAddress": { "Street": "270 Park Avenue", "City": "New York", "State": "NY", "PostalCode": "10017", "Country": "US" },
              "RecipientAddress": { "Street": "Rua Augusta 100", "City": "Lisboa", "State": null, "PostalCode": "1100-053", "Country": "PT" }
            },
            "SettlementCurrency": "EUR"
          },
          "CreatedBy": "creator",
          "CreatedAt": "2026-08-01T12:30:00+00:00"
        }
        """;

    private static Guid Id(int suffix) => new($"00000000-0000-0000-0000-{suffix:D12}");
}
