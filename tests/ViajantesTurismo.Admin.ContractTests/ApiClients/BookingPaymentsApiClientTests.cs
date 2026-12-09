using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.ContractTests.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class BookingPaymentsApiClientTests
{
    private const string HistoryJson = """
        {
          "bookingId":"11111111-1111-1111-1111-111111111111",
          "version":7,
          "obligationCurrency":"EUR",
          "termsStale":false,
          "approvedObligationEuro":1200,
          "outstandingEuro":800,
          "unallocatedEuroCredit":0,
          "businessDate":"2026-12-09",
          "overdue":true,
          "schedules":[],
          "quotes":[],
          "receipts":[],
          "reconciliations":[],
          "allocations":[],
          "refunds":[],
          "reversals":[],
          "reviews":[]
        }
        """;

    private const string CommandResultJson = """
        {"bookingId":"11111111-1111-1111-1111-111111111111","resourceId":"33333333-3333-3333-3333-333333333333"}
        """;

    private const string IdempotencyKey = "payment-command-key";

    private static readonly Guid BookingId = BookingPaymentsApiClientTestsHelpers.BookingId;
    private static readonly Guid RecordId = BookingPaymentsApiClientTestsHelpers.RecordId;
    private static readonly Guid ResourceId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Theory]
    [InlineData(false, "/api/v1/bookings/11111111-1111-1111-1111-111111111111/finances")]
    [InlineData(true, "/api/v1/bookings/11111111-1111-1111-1111-111111111111/finances/details")]
    public async Task Financial_history_is_read_from_the_summary_or_the_sensitive_details_route(bool sensitive, string expectedPath)
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse(HistoryJson);
        });
        var sut = new BookingPaymentsApiClient(httpClient);

        // Act
        var outcome = sensitive
            ? await sut.GetSensitiveDetails(BookingId, TestContext.Current.CancellationToken)
            : await sut.GetByBookingId(BookingId, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET {expectedPath}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var history = outcome.Value.ShouldNotBeNull();
        history.BookingId.ShouldBe(BookingId);
        history.Version.ShouldBe(7);
        history.OutstandingEuro.ShouldBe(800m);
        history.Overdue.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, "/api/v1/bookings/11111111-1111-1111-1111-111111111111/finances/projection")]
    [InlineData(true, "/api/v1/bookings/11111111-1111-1111-1111-111111111111/finances/projection/details")]
    public async Task A_financial_page_without_a_window_is_read_without_a_query(bool sensitive, string expectedPath)
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse($$"""{"history":{{HistoryJson}},"windows":[]}""");
        });
        var sut = new BookingPaymentsApiClient(httpClient);
        var pageRequest = new BookingFinancialPageRequestDto();

        // Act
        var outcome = sensitive
            ? await sut.GetSensitivePage(BookingId, pageRequest, TestContext.Current.CancellationToken)
            : await sut.GetPage(BookingId, pageRequest, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET {expectedPath}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var page = outcome.Value.ShouldNotBeNull();
        page.History.BookingId.ShouldBe(BookingId);
        page.Windows.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_financial_page_sends_every_requested_window_value_in_invariant_form()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            requestPath = message.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttp.JsonResponse($$"""{"history":{{HistoryJson}},"windows":[]}""");
        });
        var sut = new BookingPaymentsApiClient(httpClient);
        var pageRequest = new BookingFinancialPageRequestDto
        {
            Section = BookingFinancialSection.Receipts,
            Page = 3,
            PageSize = 1000,
            ParentId = RecordId,
        };

        // Act
        var outcome = await sut.GetPage(BookingId, pageRequest, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe(
            $"/api/v1/bookings/{BookingId}/finances/projection?section=Receipts&page=3&pageSize=1000&parentId={RecordId}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task A_financial_page_requires_a_request()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse("{}"));
        var sut = new BookingPaymentsApiClient(httpClient);
        Func<Task> action = async () => await sut.GetPage(BookingId, null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await action.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }

    [Fact]
    public async Task A_financial_history_without_its_required_values_is_malformed()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse("{}"));
        var sut = new BookingPaymentsApiClient(httpClient);

        // Act
        var outcome = await sut.GetByBookingId(BookingId, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("DraftSchedule", "schedules")]
    [InlineData("ApproveSchedule", "schedules/22222222-2222-2222-2222-222222222222/approve")]
    [InlineData("DraftQuote", "quotes")]
    [InlineData("ApproveQuote", "quotes/22222222-2222-2222-2222-222222222222/approve")]
    [InlineData("RecordReceipt", "receipts")]
    [InlineData("DraftReconciliation", "receipts/22222222-2222-2222-2222-222222222222/reconciliations")]
    [InlineData("ApproveReconciliation", "reconciliations/22222222-2222-2222-2222-222222222222/approve")]
    [InlineData("Allocate", "receipts/22222222-2222-2222-2222-222222222222/allocations")]
    [InlineData("ReleaseAllocations", "allocation-releases")]
    [InlineData("ReverseReceipt", "receipts/22222222-2222-2222-2222-222222222222/reversals")]
    [InlineData("DraftRefund", "receipts/22222222-2222-2222-2222-222222222222/refunds")]
    [InlineData("ApproveRefund", "refunds/22222222-2222-2222-2222-222222222222/approve")]
    [InlineData("CorrectRefund", "refunds/22222222-2222-2222-2222-222222222222/corrections")]
    [InlineData("Review", "records/22222222-2222-2222-2222-222222222222/review")]
    [InlineData("WithdrawApproval", "records/22222222-2222-2222-2222-222222222222/withdraw-approval")]
    public async Task Each_financial_command_posts_its_body_and_idempotency_key_to_its_route(string command, string expectedRoute)
    {
        // Arrange
        var request = string.Empty;
        string? body = null;
        IEnumerable<string>? keys = null;
        using var httpClient = ContractHttp.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            message.Headers.TryGetValues(ContractConstants.IdempotencyKeyHeaderName, out keys);
            return ContractHttp.JsonResponse(CommandResultJson);
        });
        var sut = new BookingPaymentsApiClient(httpClient);

        // Act
        var outcome = await BookingPaymentsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"POST /api/v1/bookings/{BookingId}/finances/{expectedRoute}");
        body.ShouldNotBeNull().ShouldContain("\"expectedVersion\":7", StringComparison.Ordinal);
        keys.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(IdempotencyKey);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var result = outcome.Value.ShouldNotBeNull();
        result.BookingId.ShouldBe(BookingId);
        result.ResourceId.ShouldBe(ResourceId);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.Created, HttpOutcomeKind.UnexpectedStatus)]
    public async Task A_financial_command_reports_a_refusal_with_its_status(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new BookingPaymentsApiClient(httpClient);

        // Act
        var outcome = await BookingPaymentsApiClientTestsHelpers.Send(sut, "ApproveSchedule", IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task A_financial_command_names_the_refused_field_of_a_validation_problem()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse(
            """{"errors":{"ObligationEuro":["The obligation must be positive."]}}""",
            HttpStatusCode.BadRequest));
        var sut = new BookingPaymentsApiClient(httpClient);

        // Act
        var outcome = await BookingPaymentsApiClientTestsHelpers.Send(sut, "DraftSchedule", IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull()["ObligationEuro"].ShouldHaveSingleItem().ShouldBe("The obligation must be positive.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_financial_command_is_not_sent_without_an_idempotency_key(string key)
    {
        // Arrange
        var requestCount = 0;
        using var httpClient = ContractHttp.CreateClient(_ =>
        {
            requestCount++;
            return ContractHttp.JsonResponse(CommandResultJson);
        });
        var sut = new BookingPaymentsApiClient(httpClient);
        Func<Task> action = async () => await BookingPaymentsApiClientTestsHelpers.Send(sut, "RecordReceipt", key, TestContext.Current.CancellationToken);

        // Act
        _ = await action.ShouldThrow<ArgumentException>();

        // Assert
        requestCount.ShouldBe(0);
    }
}
