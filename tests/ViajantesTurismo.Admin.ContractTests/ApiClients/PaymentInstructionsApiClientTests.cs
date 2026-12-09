using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.ContractTests.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class PaymentInstructionsApiClientTests
{
    private const string InstructionJson = """
        {
          "document":{
            "id":"22222222-2222-2222-2222-222222222222",
            "bookingId":"11111111-1111-1111-1111-111111111111",
            "revision":1,
            "templateId":"payment-instructions",
            "templateVersion":"1",
            "sourceVersion":"SOURCE-VERSION",
            "status":0,
            "fields":[],
            "createdAt":"2026-12-09T09:00:00Z",
            "updatedAt":"2026-12-09T09:00:00Z",
            "hasFinalizedArtifact":false,
            "requiresManualReview":false,
            "manualReviewReasons":0
          },
          "documentVersion":4,
          "accountId":"44444444-4444-4444-4444-444444444444",
          "accountRevisionId":"55555555-5555-5555-5555-555555555555",
          "maskedRecipient":"**** 1234",
          "eligible":true,
          "euroAmount":400,
          "settlementAmount":400,
          "settlementCurrency":"EUR",
          "paymentReference":"VT-0001",
          "approval":{"createdBy":"staff-1","createdAt":"2026-12-09T09:00:00Z","selfApproved":false},
          "reviews":[]
        }
        """;

    private const string IdempotencyKey = "instruction-command-key";

    private static readonly Guid BookingId = PaymentInstructionsApiClientTestsHelpers.BookingId;
    private static readonly Guid InstructionId = PaymentInstructionsApiClientTestsHelpers.InstructionId;

    [Theory]
    [InlineData(false, "/api/v1/documents/bookings/11111111-1111-1111-1111-111111111111/payment-instructions/page?page=2&pageSize=1000")]
    [InlineData(true, "/api/v1/documents/bookings/11111111-1111-1111-1111-111111111111/payment-instructions/page?page=2&pageSize=1000&latestReviewOnly=true")]
    public async Task A_booking_page_asks_for_the_latest_review_only_when_the_client_was_created_for_it(bool latestReviewOnly, string expectedPath)
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse($$"""{"items":[{{InstructionJson}}],"page":2,"pageSize":1000,"total":1001}""");
        });
        var sut = latestReviewOnly
            ? PaymentInstructionsApiClient.WithLatestReviewOnly(httpClient)
            : new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await sut.ListPageForBooking(BookingId, 2, 1000, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET {expectedPath}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(1001);
        page.Items.ShouldHaveSingleItem().PaymentReference.ShouldBe("VT-0001");
    }

    [Fact]
    public async Task A_review_page_is_read_from_the_reviews_route_of_the_instruction()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse("""
                {"items":[{"targetId":"22222222-2222-2222-2222-222222222222","targetRevision":3,"reviewerId":"staff-2",
                           "reviewedAt":"2026-12-09T10:00:00Z","changesRequested":true}],"page":1,"pageSize":25,"total":1}
                """);
        });
        var sut = PaymentInstructionsApiClient.WithLatestReviewOnly(httpClient);

        // Act
        var outcome = await sut.GetReviewPage(InstructionId, 1, 25, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET /api/v1/documents/{InstructionId}/payment-instructions/reviews?page=1&pageSize=25");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var review = outcome.Value.ShouldNotBeNull().Items.ShouldHaveSingleItem();
        review.ReviewerId.ShouldBe("staff-2");
        review.ChangesRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task An_instruction_is_read_with_its_document_and_approval()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse(InstructionJson);
        });
        var sut = new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await sut.GetById(InstructionId, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET /api/v1/documents/{InstructionId}/payment-instructions");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var instruction = outcome.Value.ShouldNotBeNull();
        instruction.Document.Id.ShouldBe(InstructionId);
        instruction.DocumentVersion.ShouldBe(4);
        instruction.Approval.CreatedBy.ShouldBe("staff-1");
    }

    [Theory]
    [InlineData("Generate", HttpStatusCode.Created, "bookings/11111111-1111-1111-1111-111111111111/payment-instructions")]
    [InlineData("Regenerate", HttpStatusCode.Created, "bookings/11111111-1111-1111-1111-111111111111/payment-instructions/22222222-2222-2222-2222-222222222222/regenerate")]
    [InlineData("Approve", HttpStatusCode.OK, "22222222-2222-2222-2222-222222222222/payment-instructions/approve")]
    [InlineData("Finalize", HttpStatusCode.OK, "22222222-2222-2222-2222-222222222222/payment-instructions/finalize")]
    [InlineData("WithdrawApproval", HttpStatusCode.OK, "22222222-2222-2222-2222-222222222222/payment-instructions/withdraw-approval")]
    [InlineData("Void", HttpStatusCode.OK, "22222222-2222-2222-2222-222222222222/payment-instructions/void")]
    [InlineData("Review", HttpStatusCode.OK, "22222222-2222-2222-2222-222222222222/payment-instructions/review")]
    public async Task Each_instruction_command_posts_its_body_and_idempotency_key_to_its_route(
        string command, HttpStatusCode successStatus, string expectedRoute)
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
            return ContractHttp.JsonResponse(InstructionJson, successStatus);
        });
        var sut = new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await PaymentInstructionsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"POST /api/v1/documents/{expectedRoute}");
        body.ShouldNotBeNull().ShouldContain("\"expectedDocumentVersion\":4", StringComparison.Ordinal);
        keys.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(IdempotencyKey);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().PaymentReference.ShouldBe("VT-0001");
    }

    [Theory]
    [InlineData("Generate", HttpStatusCode.Created, "/api/v1/documents/bookings/11111111-1111-1111-1111-111111111111/payment-instructions?latestReviewOnly=true")]
    [InlineData("Approve", HttpStatusCode.OK, "/api/v1/documents/22222222-2222-2222-2222-222222222222/payment-instructions/approve?latestReviewOnly=true")]
    public async Task A_latest_review_client_asks_commands_for_the_latest_review_only(
        string command, HttpStatusCode successStatus, string expectedPath)
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            requestPath = message.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttp.JsonResponse(InstructionJson, successStatus);
        });
        var sut = PaymentInstructionsApiClient.WithLatestReviewOnly(httpClient);

        // Act
        var outcome = await PaymentInstructionsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe(expectedPath);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Theory]
    [InlineData("Generate", HttpStatusCode.OK, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData("Approve", HttpStatusCode.Created, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData("Finalize", HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData("Void", HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData("Review", HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task An_instruction_command_reports_a_status_it_does_not_expect(string command, HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await PaymentInstructionsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_instruction_command_is_not_sent_without_an_idempotency_key(string key)
    {
        // Arrange
        var requestCount = 0;
        using var httpClient = ContractHttp.CreateClient(_ =>
        {
            requestCount++;
            return ContractHttp.JsonResponse(InstructionJson);
        });
        var sut = new PaymentInstructionsApiClient(httpClient);
        Func<Task> action = async () => await PaymentInstructionsApiClientTestsHelpers.Send(sut, "Approve", key, TestContext.Current.CancellationToken);

        // Act
        _ = await action.ShouldThrow<ArgumentException>();

        // Assert
        requestCount.ShouldBe(0);
    }
}
