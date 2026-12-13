using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class PaymentAccountsApiClientTests
{
    private const string AccountJson = """
        {
          "settlementCurrency":"EUR",
          "id":"11111111-1111-1111-1111-111111111111",
          "version":3,
          "label":"Main euro account",
          "status":1,
          "kind":1,
          "revisionId":"22222222-2222-2222-2222-222222222222",
          "revision":2,
          "maskedIdentifier":"**** 1234",
          "createdBy":"staff-1",
          "createdAt":"2026-12-09T09:00:00Z",
          "verificationMethod":2,
          "selfApproved":false,
          "reviewOutcome":1,
          "requiresAttention":false
        }
        """;

    private const string RecipientJson = """
        {"settlementCurrency":"EUR","kind":1,"recipientName":"Viajantes Turismo","iban":"DE00123456781234","bic":"DEUTDEFF"}
        """;

    private const string IdempotencyKey = "account-command-key";

    private static readonly Guid AccountId = PaymentAccountsApiClientTestsHelpers.AccountId;

    [Theory]
    [InlineData(false, "/api/v1/payment-accounts/page?page=2&pageSize=1000")]
    [InlineData(true, "/api/v1/payment-accounts/page?page=2&pageSize=1000&verifiedOnly=true")]
    public async Task An_account_page_filters_to_verified_accounts_only_when_asked(bool verifiedOnly, string expectedPath)
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse($$"""{"items":[{{AccountJson}}],"page":2,"pageSize":1000,"total":1001}""");
        });
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await sut.ListPage(2, 1000, verifiedOnly, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET {expectedPath}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(1001);
        page.Items.ShouldHaveSingleItem().Status.ShouldBe(PaymentAccountStatusDto.Verified);
    }

    [Fact]
    public async Task An_account_is_read_by_its_ID_with_the_masked_identifier_only()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse(AccountJson);
        });
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await sut.GetById(AccountId, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET /api/v1/payment-accounts/{AccountId}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var account = outcome.Value.ShouldNotBeNull();
        account.Id.ShouldBe(AccountId);
        account.MaskedIdentifier.ShouldBe("**** 1234");
        account.VerificationMethod.ShouldBe(PaymentAccountVerificationMethodDto.BankConfirmation);
    }

    [Fact]
    public async Task An_unknown_account_is_reported_as_not_found()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await sut.GetById(AccountId, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Sensitive_details_are_read_from_the_recipient_route()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse($$"""{"account":{{AccountJson}},"recipient":{{RecipientJson}}}""");
        });
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await sut.GetSensitiveDetails(AccountId, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"GET /api/v1/payment-accounts/{AccountId}/recipient");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var details = outcome.Value.ShouldNotBeNull();
        details.Account.Id.ShouldBe(AccountId);
        details.Recipient.Iban.ShouldBe("DE00123456781234");
    }

    [Theory]
    [InlineData("Create", "POST", HttpStatusCode.Created, "/api/v1/payment-accounts")]
    [InlineData("Update", "PUT", HttpStatusCode.OK, "/api/v1/payment-accounts/11111111-1111-1111-1111-111111111111")]
    [InlineData("Verify", "POST", HttpStatusCode.OK, "/api/v1/payment-accounts/11111111-1111-1111-1111-111111111111/verify")]
    [InlineData("Review", "POST", HttpStatusCode.OK, "/api/v1/payment-accounts/11111111-1111-1111-1111-111111111111/review")]
    [InlineData("Retire", "POST", HttpStatusCode.OK, "/api/v1/payment-accounts/11111111-1111-1111-1111-111111111111/retire")]
    [InlineData("WithdrawVerification", "POST", HttpStatusCode.OK, "/api/v1/payment-accounts/11111111-1111-1111-1111-111111111111/withdraw-verification")]
    public async Task Each_account_command_sends_its_body_and_idempotency_key_to_its_route(
        string command, string expectedMethod, HttpStatusCode successStatus, string expectedPath)
    {
        // Arrange
        var request = string.Empty;
        var hasBody = false;
        IEnumerable<string>? keys = null;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            hasBody = message.Content is not null;
            message.Headers.TryGetValues(ContractConstants.IdempotencyKeyHeaderName, out keys);
            return ContractHttp.JsonResponse(AccountJson, successStatus);
        });
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await PaymentAccountsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"{expectedMethod} {expectedPath}");
        hasBody.ShouldBeTrue();
        keys.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(IdempotencyKey);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().Label.ShouldBe("Main euro account");
    }

    [Theory]
    [InlineData("Create", HttpStatusCode.OK, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData("Update", HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData("Verify", HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData("Retire", HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task An_account_command_reports_a_status_it_does_not_expect(string command, HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await PaymentAccountsApiClientTestsHelpers.Send(sut, command, IdempotencyKey, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_account_command_is_not_sent_without_an_idempotency_key(string key)
    {
        // Arrange
        var requestCount = 0;
        using var httpClient = ContractHttp.CreateClient(_ =>
        {
            requestCount++;
            return ContractHttp.JsonResponse(AccountJson);
        });
        var sut = new PaymentAccountsApiClient(httpClient);
        Func<Task> action = async () => await PaymentAccountsApiClientTestsHelpers.Send(sut, "Create", key, TestContext.Current.CancellationToken);

        // Act
        _ = await action.ShouldThrow<ArgumentException>();

        // Assert
        requestCount.ShouldBe(0);
    }
}
