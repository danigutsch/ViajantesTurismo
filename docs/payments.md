# Payments for solo owners and small teams

The payment workflow keeps obligations in the currency of the booking's tour (BRL, EUR or USD) and
records already performed transfers in any of the three currencies. It never initiates a bank transfer.
A settlement in the tour's currency needs no quote; any other currency needs an agreed quote into it.

## Staff workflow

Independent review follows the company's staffing. The Admin-managed **Staff** directory decides how
many active staff members exist. The initial member is registered when an Admin opens the
**Staff** page or makes the first decision that reads the count, so a fresh installation counts one.
Signing in alone registers nobody.

**Register only people who hold the Admin role.** The Staff page shows this warning above the
registration form: the directory cannot check roles, and every active member counts toward the
two-person control. An Operator or Reader registered as staff turns on the two-person control, and
nobody can satisfy it because only an Admin may approve or review. To recover, deactivate that
member: everything pending then completes with the sole Admin.

The two-person control looks only at the staff active now. A record created or drafted while two or
more members were active needs no second person once one member is active, so a sole Admin creates,
approves and completes every quote, refund, reconciliation, payment instruction, payment account and
schedule alone. This also means an Admin can bypass the control by deactivating the other member. The
deactivation is audited in the staff directory audit, and the owner accepts the bypass because the
company runs with one Admin. A sole Admin cannot obtain an independent review, because none exists,
and cannot deactivate the last member.

- **One active staff member:** independent review isn't possible and isn't required. The sole Admin
  creates and explicitly approves the same record. The record is marked self-approved and stores the
  staff count it used, and Management doesn't offer a review that nobody could give.
- **Two or more active staff members:** a different active member must take part before an account,
  schedule, quote, reconciliation, refund or payment instruction completes. That member either
  approves the record or accepts an independent review of the current revision, after which the
  creator may approve. A creator's own review is rejected. A review by a member who has since been
  deactivated doesn't count.

When Management can't read the staff directory, it hides independent review and shows a notice
instead. The Admin API still applies the rule to every completion.

Saving a draft never approves it. Confirmation summaries show the current revision, amounts,
recipient and relevant expiry before approval. Creator, approver, timestamps, reason codes and the
active staff count remain in the history; self-approved records are visibly marked. Restoring a
stored record rejects a self-approval that claims two or more active members without an accepted
independent review.

Reviews record the reviewer, immutable revision and outcome. A request for changes flags attention
without withdrawing an existing approval. A changed recipient or replacement terms require a new
revision and fresh review. Version preconditions reject stale concurrent changes.

Operators can read masked payment information and record actual receipts pending reconciliation.
Only Admins access complete recipient details or evidence references, manage accounts, approve,
allocate, reconcile, refund, reverse, generate or download instructions. These restrictions are
also enforced by the API.

Finances pages retained records and action choices independently. The first view shows up to
25 records per list and up to five linked entries per record. Older receipts, quotes and installments
remain available through the relevant pager. An Admin may explicitly reveal sensitive references
on the displayed receipt, quote or refund page, which records a sensitive access audit.

Payment instructions request separate pages of approved settlement quotes and outstanding installments.
Selections stay available while browsing one financial revision. When the financial revision changes,
the form reloads both choice pages and asks the operator to select the terms again.
Balances and the version used for confirmation come from the complete ledger.

The Management collection routes bound the response and the rendered data. Each financial read
still loads, decrypts and validates the single protected booking snapshot. The full history and
sensitive history API routes retain their existing response shapes.

1. Open **Payment accounts**, save a recipient draft, independently check it against a bank or
   recipient source, then explicitly attest the method and check time. Identifier validation proves
   format, not ownership. IBAN/BIC, Brazilian bank details and typed Pix identifiers use reusable
   SharedKernel value objects. Pix and Brazilian bank accounts settle in BRL, and a US bank account settles
   in USD; an IBAN account settles in the currency the bank holds it in. See
   [US bank accounts](#us-bank-accounts) for what a dollar account needs.
2. Open a booking's **Finances** page. Save ordered installments with calendar due dates and exact
   cents, in the tour's currency, that sum to the obligation; approve the summary separately. Approved terms are immutable.
   Price or installment changes need a replacement revision. Existing allocations remain historical
   until an Admin explicitly releases and assigns them to selected replacement installments.
3. For settlement in a currency other than the tour's, record an agreed quote: the settlement currency,
   its rate per unit of the tour's currency, source, agreement reference, agreement instant and explicit expiry.
   Approve it explicitly. Public informational rates are not used as agreed transaction quotes.
   Historical quote evidence can be approved after expiry, but expired quotes cannot generate, finalize or deliver new instructions.
4. Generate **Payment instructions** from selected outstanding installments and a verified recipient.
   Approve and finalize the immutable summary, then download printable HTML through the authenticated
   proxy. A regenerated instruction whose source data or template changed shows a notice next to
   **Approve** naming the pending reasons (source data, template, or both). Approving it accepts those
   changes in the same decision: the acknowledgement is recorded with the approval, attributed to the
   approver, and saved atomically, so a failed approval saves nothing. The generic document
   acknowledgement route still refuses payment instructions. Rounding uses midpoint away from zero; each installment carries an explicit cumulative
   rounding adjustment. Financial fields cannot be edited as document text.
5. Record gross receipt, fees, actual settlement currency, calendar payment date, bank reference and,
   when evidenced, exact bank settlement instant. Select proposed installments from the latest schedule, including draft terms when still unapproved.
   These selections do not approve terms or settle installments. A receipt remains
   pending until explicit Admin reconciliation approves its credit and allocation, kept in the tour's currency.
6. Exact reconciliation requires matching frozen amounts, reference, currency, fees, selected
   installments, timely due date and evidenced settlement instant. Late, short, excess, fee-bearing
   or mismatched receipts require the corresponding explicit reason. Cash and credit remain
   separate, but the first credit of a receipt cannot exceed its gross cash at the agreed
   conversion. Residual cash can be credited later using the receipt's original agreed conversion
   basis; each additional reconciliation is appended and explicitly approved. Unapplied credit
   can be allocated later or refunded.
7. Record an already performed partial or full refund with its original cash basis, credit to
   reverse, selected original allocations, actual settlement and transfer evidence. Refunds
   in a currency other than the tour's require a newly agreed refund quote. Approval reverses selected credit; an obligation
   adjustment determines any remaining debt. Processing fees do not prevent refunding the original
   gross receipt. Actual settlement and FX differences remain distinct. Cumulative limits prevent
   overrefunds. Correct an erroneous active refund record explicitly before fully reversing its
   original receipt. Release conflicting allocations before a correction restores previously reversed
   credit. Neither correction nor reversal performs a transfer or deletes history.

Cancellation stops new instructions without erasing debt or calculating fees. Approve an explicit
replacement obligation with a cancellation-adjustment reason. Bookings with financial history cannot
be deleted. Overdue status uses the configured business date, independently of payment state.

Account replacement, retirement, withdrawal, stale terms, cancellation, quote expiry, supersession
and voiding block further affected instruction delivery. Every finalization and download rechecks
eligibility. Regeneration creates an immutable revision and starts only from the current revision.
Files already downloaded cannot be revoked.

### US bank accounts

A US bank account has no IBAN. It receives dollars by ACH, by domestic wire or, from abroad, by SWIFT wire, and each way
needs different details. The recipient therefore carries:

| Detail | Rule | Used for |
| --- | --- | --- |
| Account number | 1 to 17 digits or capital letters, the length of the ACH account field | Every transfer |
| Account type | Checking or savings | Every transfer |
| ACH routing number | Nine digits with a valid prefix and check digit | ACH transfers |
| Wire routing number | Nine digits with a valid prefix and check digit | Domestic wires |
| BIC | Optional; 8 or 11 characters | Wires from outside the United States |
| Bank name and address | Required; the state too for an address in the United States | Wires |
| Recipient address | Required; the state too for an address in the United States | Wires |

At least one routing number is required. The two are separate because a bank may use different numbers for ACH and for
wires, and a transfer with the wrong one can fail. Enter the same number twice when the bank uses one for both. The payment
instructions name the use of each number and say **Not provided** for a missing one, so a payer does not guess.

Addresses are stored in parts, not as free text, because the ISO 20022 wire formats ask for at least the town and the
country on their own. The check digit finds typing mistakes. It does not prove that a bank uses the number or
that the account exists, so the independent check in step 1 still applies. A rejected detail is reported on its own field.

## Persistence and operation

The `InitialAdmin` migration creates protected accounts, financial histories, instruction snapshots
and metadata-only audits. It is applied before the Admin API starts. Payment
state stores currencies as ISO 4217 codes. A rollback with financial evidence fails closed.

Receipts exist only inside the protected financial history. They retain settlement method, currency,
gross, fees, net, creator and calendar payment date. Booking balances and status derive only from
approved obligations and unreversed allocations. Before approval there is no inferred debt from
the booking price, and pending cash does not settle installments. Booking pages link to the financial
workflow, which is the only payment path. Booking dates, tour schedules, customer birth dates,
installments and receipt dates are calendar dates.

Financial commands and generation require `Idempotency-Key`; retain the exact key and request after
an unknown outcome. A changed payload cannot reuse the key, and of two requests that use one key at the same
time only one runs. The versions of the tour, the payment account and the document lineage prevent concurrent
overallocations, overrefunds and recipient-retirement races: the command that saves last fails with `409` and
the problem code `concurrency_conflict` and stores nothing. Immutable database records and atomic
changes/audits keep the evidence. The UI retains pending submissions until their outcome is known.

The payment endpoints live under `/api/v1/payment-accounts`, `/api/v1/bookings/{id}/finances`, and
payment instruction operations under `/api/v1/documents`. Collection reads are paged; an instruction
read carries its latest independent review and the `reviews` resource pages the full history. Sensitive responses use `no-store`; downloads also
require authorization, attachment disposition and `nosniff`. Do not log account details, financial
payloads, payment references, request/response bodies or protected ciphertext. Telemetry processors
remove financial and recipient attributes.

### Encryption configuration

The rollout flag is owned by the Admin application maintainers and Operations and defaults to
disabled. Its cleanup review is triggered after encryption and migration
have been verified in production; removing it must preserve all authorization and delivery checks.
Provision these settings through the deployment's existing secret
configuration; do not commit certificate passwords or private keys:

| Setting | Required value |
| --- | --- |
| `Payments:Enabled` | `true` only after rollout gates pass |
| `Payments:BusinessTimeZone` | Explicit supported business time-zone identifier |
| `Payments:Protection:KeyDirectory` | Existing absolute persistent directory |
| `Payments:Protection:CertificatePath` | Absolute PFX path with its private key |
| `Payments:Protection:CertificatePassword` | PFX password when present |
| `Payments:Protection:PreviousCertificates:{index}:Path` | Retained previous private PFX for rotation |
| `Payments:Protection:PreviousCertificates:{index}:Password` | Previous PFX password when present |

Existing `KeyBoundDataProtector` binds ciphertext to each record and separate Admin account, ledger,
snapshot and artifact purposes. Keys persist on disk and are certificate-protected. Startup and
reads fail closed; there is no plaintext fallback. Keep encryption configuration available for
historical reads even if the feature is disabled.

Back up the database, complete historical key ring and every private certificate/password needed
to decrypt it, using separately controlled encrypted storage. **Deleting historical keys or losing
private certificates makes existing records unreadable.** Preserve application name and purpose
identifiers during recovery. Restore these together in an isolated environment and verify historical
accounts, ledger snapshots and finalized HTML before reopening access. During certificate rotation,
install the new certificate and retain previous certificates for decryption; keep historical keys.
Follow [Microsoft's persistence guidance](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview)
and [key-management guidance](https://learn.microsoft.com/aspnet/core/security/data-protection/implementation/key-management).

### Rollout and retention

Deploy persistent encryption configuration and migrations before enabling the workflow. Verify a
single Admin lifecycle, the two-member review rule, shared drafts, permissions, settlement with and without
a quote, concurrency, restart and key recovery in the target environment. The migration refuses rollback that would erase
new financial records; use a reviewed forward recovery or restore procedure.

Document retention follows the accepted
[retention policy](operations/document-retention-and-legal-hold.md): unfinalized drafts expire after
30 days, metadata audits after 24 months, and finalized artifacts are kept indefinitely. Payment
snapshots follow their document's retention. This implementation makes no GDPR/LGPD compliance claim.

## Follow-ups

Secure customer links, automated delivery, provider-sourced agreed FX quotes and bank reconciliation
remain separate follow-ups. Optional organizational mandatory dual approval can be added later;
it is never a prerequisite for solo or shared operation.
