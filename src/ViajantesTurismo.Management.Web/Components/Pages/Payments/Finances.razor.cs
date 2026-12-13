using SharedKernel.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Helpers;

namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>Manages explicit terms and actual settlement without automatic approvals.</summary>
public sealed partial class Finances : IDisposable
{
    /// <summary>Gets or sets the booking whose financial history is managed.</summary>
    [Parameter]
    public Guid BookingId
    {
        get; set;
    }
    private GetBookingDto? _booking;
    private GetBookingFinancialHistoryDto? _history;
    private string? _error;
    private string? _savedMessage;
    private SubmittedFinancialForm? _submitted;
    private string? _actor;
    private PaymentStaffingState? _staffing;
    private bool OffersIndependentReview => _staffing == PaymentStaffingState.SecondPersonRequired;
    private bool _loading;
    private readonly IdempotentSubmission<GetPaymentCommandResultDto> _submission = new();
    private PaymentScheduleFormModel _schedule = new();
    private PaymentQuoteFormModel _quote = new();
    private PaymentReceiptFormModel _receipt = new();
    private PaymentReconciliationFormModel _reconciliation = new();
    private PaymentRefundFormModel _refund = new();
    private readonly List<PaymentAllocationFormRow> _allocations = [];
    private readonly List<PaymentAllocationFormRow> _releases = [];
    private Guid _allocationReceipt;
    private string _instructionId = string.Empty;
    private string? _action;
    private Guid _target;
    private long _confirmationVersion;
    private string _summary = string.Empty;
    private FinancialReasonDto _reason;
    private bool _confirmed;
    private bool _changesRequested;
    private long Version => _history?.Version ?? 0;
    private bool Blocked => _loading || _submission.IsBusy || _submission.HasPending;
    private IEnumerable<FinancialReasonDto> Reasons => _action switch
    {
        "schedule" => [FinancialReasonDto.InitialObligation, FinancialReasonDto.TermsChanged, FinancialReasonDto.CancellationAdjustment],
        "reconciliation" => [FinancialReasonDto.ExactReceipt, FinancialReasonDto.LateReceipt, FinancialReasonDto.ShortReceipt, FinancialReasonDto.ExcessReceipt, FinancialReasonDto.FeeDifference, FinancialReasonDto.MismatchedReceipt],
        _ => [_reason]
    };
    /// <inheritdoc />
    public void Dispose()
    {
        _requestSerial++;
        Authentication.AuthenticationStateChanged -= OnAuthenticationStateChanged;
    }

    /// <inheritdoc />
    protected override void OnInitialized() => Authentication.AuthenticationStateChanged += OnAuthenticationStateChanged;

    private async void OnAuthenticationStateChanged(Task<AuthenticationState> state)
    {
        var actor = (await state).User.GetSubjectId();
        await InvokeAsync(() =>
        {
            _actor = actor;
            _authenticationSerial++;
            _evidence = null;
            StateHasChanged();
        });
    }

    protected override async Task OnParametersSetAsync()
    {
        _actor = (await Authentication.GetAuthenticationStateAsync()).User.GetSubjectId();
        _staffing = await PaymentStaffing.Read(StaffApi);
        await Load();
    }
    private async Task Load()
    {
        var serial = ++_requestSerial;
        var bookingId = BookingId;
        if (_booking?.Id != bookingId)
        {
            _booking = null;
            _savedMessage = null;
            ResetProjection();
            Cancel();
        }
        _loading = true;
        _error = null;
        _evidence = null;
        try
        {
            var booking = await BookingsApi.GetBookingById(bookingId, CancellationToken.None);
            if (serial != _requestSerial)
            {
                return;
            }
            if (booking is not { Kind: HttpOutcomeKind.Succeeded, Value: { } value })
            {
                _error = "Booking could not be loaded.";
                return;
            }
            var currencyChanged = Owed != value.Currency;
            _booking = value;
            if (currencyChanged)
            {
                _receipt = NewReceipt();
                _quote = NewQuote();
            }

            var result = await PaymentsApi.GetPage(bookingId, new BookingFinancialPageRequestDto(), CancellationToken.None);
            if (serial != _requestSerial)
            {
                return;
            }
            ShowHistory(result, value);
        }
        finally
        {
            if (serial == _requestSerial)
            {
                _loading = false;
            }
        }
    }
    private void ShowHistory(HttpOutcome<GetBookingFinancialPageDto> result, GetBookingDto booking)
    {
        if (result is { Kind: HttpOutcomeKind.Succeeded, Value: { } page })
        {
            if (Version != page.History.Version)
            {
                Cancel();
            }
            ApplyInitialPage(page);
        }
        else if (result.Kind == HttpOutcomeKind.NotFound && booking.FinancialVersion is null)
        {
            ResetProjection();
            Cancel();
        }
        else
        {
            _error = new HttpOutcomeMessages("Financial history could not be loaded.").For(result.Kind);
        }
    }

    /// <summary>The tour's currency, in which the booking owes.</summary>
    private string Owed => _booking?.Currency ?? string.Empty;

    /// <summary>The currencies that need an agreed quote to settle what the booking owes.</summary>
    private IEnumerable<string> QuotedCurrencies => CurrencyChoices.All.Select(currency => currency.Code).Where(code => code != Owed);

    private string RateText(GetPaymentQuoteDto quote) => $"{quote.Rate} {quote.SettlementCurrency}/{Owed}";

    private PaymentReceiptFormModel NewReceipt() => new() { SettlementCurrency = Owed };

    private PaymentQuoteFormModel NewQuote() => new() { SettlementCurrency = QuotedCurrencies.First() };

    private void SelectReconciliation(GetReceiptReconciliationDto reconciliation)
    {
        var summary = $"Approve the full reconciliation for receipt {reconciliation.ReceiptId}, crediting {reconciliation.Credit} {Owed}";
        if (Window(BookingFinancialSection.ReconciliationSelections, reconciliation.Id) is { } window)
        {
            summary += $". The total number of allocations across all pages is {window.TotalCount}";
        }
        Select("reconciliation", reconciliation.Id, summary, FinancialReasonDto.MismatchedReceipt);
    }

    private void Select(string action, Guid target, string summary, FinancialReasonDto reason)
    {
        if (Blocked)
        {
            return;
        }
        _action = action;
        _target = target;
        _confirmationVersion = Version;
        _summary = summary;
        _reason = reason;
        _confirmed = false;
        _changesRequested = false;
    }
    private void Cancel()
    {
        _action = null;
        _confirmed = false;
    }
    private static DateTimeOffset Utc(DateTime? value) => value is { } date ? new(DateTime.SpecifyKind(date, DateTimeKind.Utc)) : default;
    private static InstallmentAllocationDto[] Selections(IEnumerable<PaymentAllocationFormRow> rows) => [.. rows.Select(row => new InstallmentAllocationDto { TargetId = row.TargetId, Amount = row.Amount })];
    private async Task SaveSchedule()
    {
        var input = new CreatePaymentScheduleDto
        {
            ExpectedVersion = Version,
            Obligation = _schedule.Obligation,
            Installments = [.. _schedule.Installments.Select(row => new PaymentInstallmentDto { Amount = row.Amount, DueDate = row.DueDate })]
        };
        await Submit("saving schedule draft", new("The schedule draft was saved. It is not approved yet.", () => _schedule = new()), (key, ct) => PaymentsApi.DraftSchedule(BookingId, input, key, ct));
    }
    private async Task SaveQuote()
    {
        var input = new CreatePaymentQuoteDto
        {
            ExpectedVersion = Version,
            SettlementCurrency = _quote.SettlementCurrency,
            Rate = _quote.Rate,
            Source = _quote.Source,
            Reference = _quote.Reference,
            AgreedAt = Utc(_quote.AgreedAtUtc),
            ExpiresAt = Utc(_quote.ExpiresAtUtc),
            ForRefund = _quote.ForRefund
        };
        await Submit("saving quote draft", new("The quote draft was saved. It is not approved yet.", () => _quote = NewQuote()), (key, ct) => PaymentsApi.DraftQuote(BookingId, input, key, ct));
    }
    private async Task RecordReceipt()
    {
        var input = new CreateBookingReceiptDto
        {
            ExpectedVersion = Version,
            SettlementCurrency = _receipt.SettlementCurrency,
            Gross = _receipt.Gross,
            Fees = _receipt.Fees,
            PaymentDate = _receipt.PaymentDate,
            SettledAt = _receipt.SettledAtUtc is null ? null : Utc(_receipt.SettledAtUtc),
            Reference = _receipt.Reference,
            Method = _receipt.Method,
            ProposedAllocations = Selections(_receipt.Allocations)
        };
        await Submit("recording pending receipt", new("The receipt was recorded. It is pending reconciliation.", () => _receipt = NewReceipt()), (key, ct) => PaymentsApi.RecordReceipt(BookingId, input, key, ct));
    }
    private async Task SaveReconciliation()
    {
        if (_instructionId.Length > 0 && !Guid.TryParse(_instructionId, out _))
        {
            _error = "Enter a valid instruction ID.";
            return;
        }
        var receiptId = _reconciliation.ReceiptId;
        var input = new CreateReceiptReconciliationDto
        {
            ExpectedVersion = Version,
            Credit = _reconciliation.Credit,
            QuoteId = _reconciliation.QuoteId,
            InstructionId = _instructionId.Length == 0 ? null : Guid.Parse(_instructionId),
            Allocations = Selections(_reconciliation.Allocations)
        };
        await Submit("saving reconciliation draft", new("The reconciliation draft was saved. It is not approved yet.", ClearReconciliation), (key, ct) => PaymentsApi.DraftReconciliation(BookingId, receiptId, input, key, ct));
    }
    private async Task SaveRefund()
    {
        if (!_refund.PerformedAttested)
        {
            return;
        }
        var receiptId = _refund.ReceiptId;
        var input = new CreatePaymentRefundDto
        {
            ExpectedVersion = Version,
            ActualSettlement = _refund.ActualSettlement,
            OriginalCashBasis = _refund.OriginalCashBasis,
            CreditReversed = _refund.CreditReversed,
            AmountPayable = _refund.AmountPayable,
            RefundQuoteId = _refund.RefundQuoteId,
            ReversedAllocations = Selections(_refund.Allocations),
            Reference = _refund.Reference,
            PerformedAt = Utc(_refund.PerformedAtUtc)
        };
        await Submit("saving performed refund draft", new("The refund record was saved. It is not approved yet.", () => _refund = new()), (key, ct) => PaymentsApi.DraftRefund(BookingId, receiptId, input, key, ct));
    }
    private async Task Confirm()
    {
        if (!_confirmed || _action is null || Blocked)
        {
            return;
        }
        var target = _target;
        var input = new ApproveFinancialRecordDto { ExpectedVersion = _confirmationVersion, Reason = _reason, Confirmed = true };
        var review = new ReviewFinancialRecordDto { ExpectedVersion = _confirmationVersion, ChangesRequested = _changesRequested };
        var allocation = new AllocatePaymentCreditDto { ExpectedVersion = _confirmationVersion, Reason = _reason, Confirmed = true, Allocations = Selections(_action == "release" ? _releases : _allocations) };
        Func<string, CancellationToken, Task<HttpOutcome<GetPaymentCommandResultDto>>>? command = _action switch
        {
            "schedule" => (key, ct) => PaymentsApi.ApproveSchedule(BookingId, target, input, key, ct),
            "quote" => (key, ct) => PaymentsApi.ApproveQuote(BookingId, target, input, key, ct),
            "reconciliation" => (key, ct) => PaymentsApi.ApproveReconciliation(BookingId, target, input, key, ct),
            "refund" => (key, ct) => PaymentsApi.ApproveRefund(BookingId, target, input, key, ct),
            "correct" => (key, ct) => PaymentsApi.CorrectRefund(BookingId, target, input, key, ct),
            "reverse" => (key, ct) => PaymentsApi.ReverseReceipt(BookingId, target, input, key, ct),
            "withdraw" => (key, ct) => PaymentsApi.WithdrawApproval(BookingId, target, input, key, ct),
            "review" => (key, ct) => PaymentsApi.Review(BookingId, target, review, key, ct),
            "allocate" => (key, ct) => PaymentsApi.Allocate(BookingId, target, allocation, key, ct),
            "release" => (key, ct) => PaymentsApi.ReleaseAllocations(BookingId, allocation, key, ct),
            _ => null
        };
        if (command is not null)
        {
            Action clear = _action switch
            {
                "allocate" => _allocations.Clear,
                "release" => _releases.Clear,
                _ => static () => { }
            };
            await Submit(_action, new($"The {_action} action was completed.", clear), command);
        }
    }
    private void ClearReconciliation()
    {
        _reconciliation = new();
        _instructionId = string.Empty;
    }
    private async Task Submit(string operation, SubmittedFinancialForm form, Func<string, CancellationToken, Task<HttpOutcome<GetPaymentCommandResultDto>>> command)
    {
        if (Blocked)
        {
            return;
        }
        _error = null;
        _savedMessage = null;
        _submitted = form;
        await Complete(await _submission.Submit(operation, command, CancellationToken.None));
    }
    private async Task Retry() => await Complete(await _submission.Retry(CancellationToken.None));
    private async Task Complete(HttpOutcome<GetPaymentCommandResultDto>? result)
    {
        if (result is null)
        {
            return;
        }
        if (result.Kind == HttpOutcomeKind.Succeeded)
        {
            _submitted?.Clear();
            _savedMessage = _submitted?.SavedMessage;
            Cancel();
            await Load();
        }
        else if (result.Kind == HttpOutcomeKind.Conflict)
        {
            Cancel();
            await Load();
            _error = "Financial history changed. Review the current revision before submitting again.";
        }
        else
        {
            _error = new HttpOutcomeMessages("The financial action could not be completed. Check the selected amounts, dates and required evidence.").For(result.Kind);
        }
    }
}
