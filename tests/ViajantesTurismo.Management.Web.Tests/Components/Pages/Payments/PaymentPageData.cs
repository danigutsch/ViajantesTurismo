using System.Text.Json.Nodes;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Canned JSON payloads returned by the fake payment HTTP handler.</summary>
internal static class PaymentPageData
{
    /// <summary>A staff directory with two active members, so independent review is offered.</summary>
    public const string TwoActiveStaff = """{"activeApproverCount":2,"requiresSecondPerson":true,"members":[]}""";

    /// <summary>A staff directory with one active member, so the sole Admin approves alone.</summary>
    public const string SoleActiveStaff = """{"activeApproverCount":1,"requiresSecondPerson":false,"members":[]}""";

    /// <summary>
    /// Builds one approved instruction revision whose document a database restore marked for regeneration, or the same
    /// revision without that mark.
    /// </summary>
    public static string ApprovedInstruction(Guid bookingId, bool requiresRegeneration)
    {
        var revisions = JsonNode.Parse(InstructionRevisions(bookingId, 1)).ShouldNotBeNull().AsArray();
        var document = revisions[0].ShouldNotBeNull().AsObject()["document"].ShouldNotBeNull().AsObject();
        document["status"] = 3;
        document["requiresRegeneration"] = requiresRegeneration;
        return revisions.ToJsonString();
    }

    /// <summary>Builds one unapproved instruction revision whose source or template changed and awaits acceptance by the approval.</summary>
    public static string InstructionAwaitingChangeAcceptance(Guid bookingId, int reasons, bool requiresManualReview = true)
    {
        var revisions = JsonNode.Parse(InstructionRevisions(bookingId, 1)).ShouldNotBeNull().AsArray();
        var document = revisions[0].ShouldNotBeNull().AsObject()["document"].ShouldNotBeNull().AsObject();
        document["requiresManualReview"] = requiresManualReview;
        document["manualReviewReasons"] = reasons;
        return revisions.ToJsonString();
    }

    /// <summary>Builds retained synthetic instruction revisions in newest-first order.</summary>
    public static string InstructionRevisions(Guid bookingId, int count)
    {
        var revisions = new JsonArray();
        for (var revision = count; revision >= 1; revision--)
        {
            var instruction = JsonNode.Parse(Instruction).ShouldNotBeNull().AsObject();
            var document = instruction["document"].ShouldNotBeNull().AsObject();
            document["id"] = FormattableString.Invariant($"{revision:X8}-2222-2222-2222-222222222222");
            document["bookingId"] = bookingId;
            document["revision"] = revision;
            revisions.Add(instruction);
        }

        return revisions.ToJsonString();
    }

    /// <summary>Builds one instruction with a long independent review history.</summary>
    public static string InstructionWithReviews(Guid bookingId, int count)
    {
        var revisions = JsonNode.Parse(InstructionRevisions(bookingId, 1)).ShouldNotBeNull().AsArray();
        var instruction = revisions[0].ShouldNotBeNull().AsObject();
        var document = instruction["document"].ShouldNotBeNull().AsObject();
        var documentId = document["id"].ShouldNotBeNull().GetValue<string>();
        var reviews = new JsonArray();
        for (var index = 1; index <= count; index++)
        {
            reviews.Add(new JsonObject
            {
                ["targetId"] = documentId,
                ["targetRevision"] = 1,
                ["reviewerId"] = FormattableString.Invariant($"reviewer-{index:D4}"),
                ["reviewedAt"] = "2030-01-05T12:00:00Z",
                ["changesRequested"] = index == count,
            });
        }
        instruction["reviews"] = reviews;
        return revisions.ToJsonString();
    }

    /// <summary>Builds an approved schedule and a mixed quote history for instruction choices.</summary>
    public static string InstructionChoiceHistory(Guid bookingId, int eligibleCount, long version = 12)
    {
        var history = JsonNode.Parse(History).ShouldNotBeNull().AsObject();
        history["bookingId"] = bookingId;
        history["version"] = version;
        var quotes = history["quotes"].ShouldNotBeNull().AsArray();
        var approved = quotes[0].ShouldNotBeNull().AsObject().DeepClone();
        var draft = quotes[1].ShouldNotBeNull().AsObject().DeepClone();
        var installments = new JsonArray();
        quotes.Clear();
        for (var index = 1; index <= eligibleCount + 40; index++)
        {
            var eligible = index > 40;
            var quote = (eligible ? approved : draft).DeepClone().AsObject();
            quote["id"] = FormattableString.Invariant($"{index:X8}-4444-4444-4444-444444444444");
            quotes.Add(quote);
            installments.Add(new JsonObject
            {
                ["id"] = FormattableString.Invariant($"{index:X8}-5555-5555-5555-555555555555"),
                ["dueDate"] = "2030-01-10",
                ["amount"] = 5,
                ["allocated"] = eligible ? 0 : 5,
                ["outstanding"] = eligible ? 5 : 0,
            });
        }

        var schedule = history["schedules"].ShouldNotBeNull().AsArray()[0].ShouldNotBeNull().AsObject();
        schedule["installments"] = installments;
        return history.ToJsonString();
    }

    /// <summary>Builds distinct verified accounts with synthetic masked details.</summary>
    public static string VerifiedAccounts(int count)
    {
        var accounts = new JsonArray();
        for (var index = 1; index <= count; index++)
        {
            var account = JsonNode.Parse(Account).ShouldNotBeNull().AsObject();
            account["id"] = FormattableString.Invariant($"{index:X8}-1111-1111-1111-111111111111");
            account["label"] = FormattableString.Invariant($"Verified recipient {index}");
            accounts.Add(account);
        }

        return accounts.ToJsonString();
    }

    /// <summary>Builds a masked financial history with distinct synthetic retained receipts.</summary>
    public static string HistoryWithReceipts(Guid bookingId, int count)
    {
        var history = JsonNode.Parse(History).ShouldNotBeNull().AsObject();
        var template = history["receipts"].ShouldNotBeNull().AsArray()[0].ShouldNotBeNull();
        var receipts = new JsonArray();
        for (var index = 1; index <= count; index++)
        {
            var receipt = template.DeepClone().AsObject();
            receipt["id"] = FormattableString.Invariant($"{index:X8}-3333-3333-3333-333333333333");
            receipt["reference"] = FormattableString.Invariant($"…{index:D4}");
            receipts.Add(receipt);
        }

        history["bookingId"] = bookingId;
        history["version"] = count + 12;
        history["receipts"] = receipts;
        return history.ToJsonString();
    }

    /// <summary>JSON list of payment accounts in verified, draft and retired states.</summary>
    public const string Accounts = """
        [
          {
            "id": "00000001-1111-1111-1111-111111111111",
            "revisionId": "00000002-1111-1111-1111-111111111111",
            "version": 7,
            "revision": 2,
            "label": "Verified EUR recipient",
            "kind": 1,
            "status": 1,
            "settlementCurrency": "EUR",
            "maskedIdentifier": "DE…3000",
            "createdBy": "other-admin",
            "createdAt": "2030-01-05T12:00:00Z",
            "verifiedBy": "other-admin",
            "verifiedAt": "2030-01-05T12:00:00Z",
            "verificationMethod": 1,
            "checkedAt": "2030-01-05T12:00:00Z",
            "selfApproved": true,
            "reviewedBy": "reviewer",
            "reviewedAt": "2030-01-05T12:00:00Z",
            "reviewOutcome": 2,
            "requiresAttention": true
          },
          {
            "id": "00000003-1111-1111-1111-111111111111",
            "revisionId": "00000002-1111-1111-1111-111111111111",
            "version": 7,
            "revision": 2,
            "label": "Draft recipient",
            "kind": 1,
            "status": 0,
            "settlementCurrency": "EUR",
            "maskedIdentifier": "DE…3000",
            "createdBy": "other-admin",
            "createdAt": "2030-01-05T12:00:00Z",
            "verifiedBy": null,
            "verifiedAt": null,
            "verificationMethod": 1,
            "checkedAt": "2030-01-05T12:00:00Z",
            "selfApproved": false,
            "reviewedBy": "reviewer",
            "reviewedAt": "2030-01-05T12:00:00Z",
            "reviewOutcome": 2,
            "requiresAttention": true
          },
          {
            "id": "00000004-1111-1111-1111-111111111111",
            "revisionId": "00000002-1111-1111-1111-111111111111",
            "version": 7,
            "revision": 2,
            "label": "Retired recipient",
            "kind": 1,
            "status": 2,
            "settlementCurrency": "EUR",
            "maskedIdentifier": "DE…3000",
            "createdBy": "other-admin",
            "createdAt": "2030-01-05T12:00:00Z",
            "verifiedBy": "other-admin",
            "verifiedAt": "2030-01-05T12:00:00Z",
            "verificationMethod": 1,
            "checkedAt": "2030-01-05T12:00:00Z",
            "selfApproved": true,
            "reviewedBy": "reviewer",
            "reviewedAt": "2030-01-05T12:00:00Z",
            "reviewOutcome": 2,
            "requiresAttention": true
          }
        ]
        """;

    /// <summary>JSON for a single verified payment account.</summary>
    public const string Account = """
        {
          "id": "00000001-1111-1111-1111-111111111111",
          "revisionId": "00000002-1111-1111-1111-111111111111",
          "version": 7,
          "revision": 2,
          "label": "Verified EUR recipient",
          "kind": 1,
          "status": 1,
          "settlementCurrency": "EUR",
          "maskedIdentifier": "DE…3000",
          "createdBy": "other-admin",
          "createdAt": "2030-01-05T12:00:00Z",
          "verifiedBy": "other-admin",
          "verifiedAt": "2030-01-05T12:00:00Z",
          "verificationMethod": 1,
          "checkedAt": "2030-01-05T12:00:00Z",
          "selfApproved": true,
          "reviewedBy": "reviewer",
          "reviewedAt": "2030-01-05T12:00:00Z",
          "reviewOutcome": 2,
          "requiresAttention": true
        }
        """;

    /// <summary>JSON for a payment recipient with its account.</summary>
    public const string Recipient = """
        {
          "account": {
            "id": "00000001-1111-1111-1111-111111111111",
            "revisionId": "00000002-1111-1111-1111-111111111111",
            "version": 7,
            "revision": 2,
            "label": "Verified EUR recipient",
            "kind": 1,
            "status": 1,
            "settlementCurrency": "EUR",
            "maskedIdentifier": "DE…3000",
            "createdBy": "other-admin",
            "createdAt": "2030-01-05T12:00:00Z",
            "verifiedBy": "other-admin",
            "verifiedAt": "2030-01-05T12:00:00Z",
            "verificationMethod": 1,
            "checkedAt": "2030-01-05T12:00:00Z",
            "selfApproved": true,
            "reviewedBy": "reviewer",
            "reviewedAt": "2030-01-05T12:00:00Z",
            "reviewOutcome": 2,
            "requiresAttention": true
          },
          "recipient": {
            "kind": 1,
            "settlementCurrency": "EUR",
            "recipientName": "Checked recipient",
            "iban": "DE89370400440532013000",
            "bic": "COBADEFFXXX"
          }
        }
        """;

    /// <summary>JSON for a booking financial history.</summary>
    public const string History = """
        {
          "bookingId": "00000020-1111-1111-1111-111111111111",
          "version": 12,
          "obligationCurrency": "EUR",
          "termsStale": false,
          "approvedObligation": 100,
          "outstanding": 50,
          "unallocatedCredit": 70,
          "businessDate": "2030-01-05",
          "overdue": false,
          "schedules": [
            {
              "id": "00000006-1111-1111-1111-111111111111",
              "revision": 1,
              "obligation": 100,
              "bookingPrice": 100,
              "status": 1,
              "approvalWithdrawn": false,
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": "other-admin",
                "approvedAt": "2030-01-05T12:00:00Z",
                "approvalReason": 1,
                "selfApproved": true
              },
              "installments": [
                {
                  "id": "00000005-1111-1111-1111-111111111111",
                  "amount": 100,
                  "dueDate": "2030-01-10",
                  "allocated": 50,
                  "outstanding": 50
                }
              ]
            },
            {
              "id": "00000007-1111-1111-1111-111111111111",
              "revision": 2,
              "obligation": 100,
              "bookingPrice": 100,
              "status": 0,
              "approvalWithdrawn": false,
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": null,
                "approvedAt": null,
                "approvalReason": 1,
                "selfApproved": false
              },
              "installments": [
                {
                  "id": "00000021-1111-1111-1111-111111111111",
                  "amount": 100,
                  "dueDate": "2030-01-10",
                  "allocated": 50,
                  "outstanding": 50
                }
              ]
            }
          ],
          "quotes": [
            {
              "id": "00000008-1111-1111-1111-111111111111",
              "settlementCurrency": "BRL",
              "rate": 5,
              "source": "Agreed bank quote",
              "reference": "masked",
              "agreedAt": "2030-01-05T12:00:00Z",
              "expiresAt": "2030-01-06T12:00:00Z",
              "forRefund": false,
              "approvalWithdrawn": false,
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": "other-admin",
                "approvedAt": "2030-01-05T12:00:00Z",
                "approvalReason": 1,
                "selfApproved": true
              }
            },
            {
              "id": "00000009-1111-1111-1111-111111111111",
              "settlementCurrency": "BRL",
              "rate": 5,
              "source": "Agreed bank quote",
              "reference": "masked",
              "agreedAt": "2030-01-05T12:00:00Z",
              "expiresAt": "2030-01-06T12:00:00Z",
              "forRefund": false,
              "approvalWithdrawn": false,
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": null,
                "approvedAt": null,
                "approvalReason": 1,
                "selfApproved": false
              }
            },
            {
              "id": "00000010-1111-1111-1111-111111111111",
              "settlementCurrency": "BRL",
              "rate": 5,
              "source": "Agreed bank quote",
              "reference": "masked",
              "agreedAt": "2030-01-05T12:00:00Z",
              "expiresAt": "2030-01-06T12:00:00Z",
              "forRefund": true,
              "approvalWithdrawn": false,
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": "other-admin",
                "approvedAt": "2030-01-05T12:00:00Z",
                "approvalReason": 1,
                "selfApproved": true
              }
            }
          ],
          "receipts": [
            {
              "id": "00000011-1111-1111-1111-111111111111",
              "settlementCurrency": "EUR",
              "gross": 120,
              "fees": 0,
              "net": 120,
              "paymentDate": "2030-01-05",
              "settledAt": "2030-01-05T12:00:00Z",
              "reference": "masked",
              "createdBy": "other-admin",
              "createdAt": "2030-01-05T12:00:00Z",
              "method": 3,
              "reversed": false,
              "pendingReconciliation": false,
              "approvedCredit": 120,
              "unallocatedCredit": 70,
              "unallocatedCashCredit": 0,
              "refundableCashBasis": 120,
              "settlementDifference": 0
            },
            {
              "id": "00000012-1111-1111-1111-111111111111",
              "settlementCurrency": "EUR",
              "gross": 120,
              "fees": 0,
              "net": 120,
              "paymentDate": "2030-01-05",
              "settledAt": "2030-01-05T12:00:00Z",
              "reference": "masked",
              "createdBy": "other-admin",
              "createdAt": "2030-01-05T12:00:00Z",
              "method": 3,
              "reversed": false,
              "pendingReconciliation": true,
              "approvedCredit": 120,
              "unallocatedCredit": 70,
              "unallocatedCashCredit": 0,
              "refundableCashBasis": 120,
              "settlementDifference": 0
            }
          ],
          "reconciliations": [
            {
              "id": "00000013-1111-1111-1111-111111111111",
              "receiptId": "00000011-1111-1111-1111-111111111111",
              "credit": 120,
              "allocations": [],
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": null,
                "approvedAt": null,
                "approvalReason": 1,
                "selfApproved": false
              }
            }
          ],
          "allocations": [
            {
              "id": "00000016-1111-1111-1111-111111111111",
              "receiptId": "00000011-1111-1111-1111-111111111111",
              "installmentId": "00000005-1111-1111-1111-111111111111",
              "originalCredit": 50,
              "activeCredit": 50
            }
          ],
          "refunds": [
            {
              "id": "00000014-1111-1111-1111-111111111111",
              "receiptId": "00000011-1111-1111-1111-111111111111",
              "originalCashBasis": 10,
              "creditReversed": 10,
              "amountPayable": 10,
              "actualSettlement": 10,
              "fxDifference": 0,
              "reference": "masked",
              "performedAt": "2030-01-05T12:00:00Z",
              "corrected": false,
              "reversedAllocations": [],
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": null,
                "approvedAt": null,
                "approvalReason": 1,
                "selfApproved": false
              }
            },
            {
              "id": "00000015-1111-1111-1111-111111111111",
              "receiptId": "00000011-1111-1111-1111-111111111111",
              "originalCashBasis": 10,
              "creditReversed": 10,
              "amountPayable": 10,
              "actualSettlement": 10,
              "fxDifference": 0,
              "reference": "masked",
              "performedAt": "2030-01-05T12:00:00Z",
              "corrected": false,
              "reversedAllocations": [],
              "approval": {
                "createdBy": "other-admin",
                "createdAt": "2030-01-05T12:00:00Z",
                "approvedBy": "other-admin",
                "approvedAt": "2030-01-05T12:00:00Z",
                "approvalReason": 1,
                "selfApproved": true
              }
            }
          ],
          "reversals": [
            {
              "id": "00000017-1111-1111-1111-111111111111",
              "targetId": "00000018-1111-1111-1111-111111111111",
              "operation": "allocation-release",
              "approvedBy": "other-admin",
              "approvedAt": "2030-01-05T12:00:00Z",
              "reason": 11,
              "allocationIds": [
                "00000016-1111-1111-1111-111111111111"
              ],
              "amount": 10
            }
          ],
          "reviews": [
            {
              "targetId": "00000006-1111-1111-1111-111111111111",
              "targetRevision": 1,
              "reviewerId": "reviewer",
              "reviewedAt": "2030-01-05T12:00:00Z",
              "changesRequested": true
            }
          ]
        }
        """;

    /// <summary>JSON for a payment instruction with its document.</summary>
    public const string Instruction = """
        {
          "document": {
            "id": "00000022-1111-1111-1111-111111111111",
            "bookingId": "00000020-1111-1111-1111-111111111111",
            "revision": 1,
            "templateId": "payment-instructions",
            "templateVersion": "1",
            "sourceVersion": "1",
            "status": 0,
            "fields": [],
            "createdAt": "2030-01-05T12:00:00Z",
            "updatedAt": "2030-01-05T12:00:00Z",
            "hasFinalizedArtifact": false
          },
          "documentVersion": 9,
          "accountId": "00000001-1111-1111-1111-111111111111",
          "accountRevisionId": "00000002-1111-1111-1111-111111111111",
          "maskedRecipient": "DE…3000",
          "eligible": true,
          "obligationCurrency": "EUR",
          "obligationAmount": 50,
          "settlementAmount": 50,
          "settlementCurrency": "EUR",
          "paymentReference": "VT-EVIDENCE",
          "approval": {
            "createdBy": "other-admin",
            "createdAt": "2030-01-05T12:00:00Z",
            "approvedBy": "other-admin",
            "approvedAt": "2030-01-05T12:00:00Z",
            "approvalReason": 1,
            "selfApproved": true
          },
          "reviews": [
            {
              "targetId": "00000006-1111-1111-1111-111111111111",
              "targetRevision": 1,
              "reviewerId": "reviewer",
              "reviewedAt": "2030-01-05T12:00:00Z",
              "changesRequested": true
            }
          ]
        }
        """;

}
