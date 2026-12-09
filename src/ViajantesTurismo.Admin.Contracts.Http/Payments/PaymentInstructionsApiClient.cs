using System.Net;
using System.Text.Json.Serialization.Metadata;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Implements explicit payment instruction operations through the document API.</summary>
public sealed class PaymentInstructionsApiClient(HttpClient httpClient) : IPaymentInstructionsApiClient
{
    private const string Prefix = "/api/v1/documents";
    private static readonly PaymentFinancialContractJsonContext Json = PaymentFinancialContractJsonContext.Default;
    private static JsonTypeInfo<ContractValidationProblemDto> Validation => PaymentHttpProblemJsonContext.Default.ContractValidationProblemDto;
    private readonly bool _latestReviewOnly;

    private PaymentInstructionsApiClient(HttpClient httpClient, bool latestReviewOnly) : this(httpClient) =>
        _latestReviewOnly = latestReviewOnly;

    /// <summary>Creates a client that requests the latest review for revision pages and successful command responses.</summary>
    public static PaymentInstructionsApiClient WithLatestReviewOnly(HttpClient httpClient) => new(httpClient, latestReviewOnly: true);

    /// <inheritdoc />
    public async Task<HttpOutcome<IReadOnlyList<GetPaymentInstructionDto>>> ListForBooking(Guid bookingId, CancellationToken ct) => await HttpOutcomeMapper.Send(httpClient,
        new HttpRequestMessage(HttpMethod.Get, new Uri($"{Prefix}/bookings/{bookingId}/payment-instructions", UriKind.Relative)), HttpStatusCode.OK, Json.IReadOnlyListGetPaymentInstructionDto, Validation, ct).ConfigureAwait(false);
    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionPageDto>> ListPageForBooking(Guid bookingId, int page, int pageSize, CancellationToken ct)
    {
        var route = FormattableString.Invariant($"{Prefix}/bookings/{bookingId}/payment-instructions/page?page={page}&pageSize={pageSize}");
        if (_latestReviewOnly)
        {
            route += "&latestReviewOnly=true";
        }
        return await HttpOutcomeMapper.Send(httpClient, new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative)),
            HttpStatusCode.OK, Json.GetPaymentInstructionPageDto, Validation, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionReviewPageDto>> GetReviewPage(Guid id, int page, int pageSize, CancellationToken ct)
    {
        var route = FormattableString.Invariant($"{Prefix}/{id}/payment-instructions/reviews?page={page}&pageSize={pageSize}");
        return await HttpOutcomeMapper.Send(httpClient, new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative)),
            HttpStatusCode.OK, Json.GetPaymentInstructionReviewPageDto, Validation, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> GetById(Guid id, CancellationToken ct) => await HttpOutcomeMapper.Send(httpClient,
        new HttpRequestMessage(HttpMethod.Get, new Uri($"{Prefix}/{id}/payment-instructions", UriKind.Relative)), HttpStatusCode.OK, Json.GetPaymentInstructionDto, Validation, ct).ConfigureAwait(false);
    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Generate(Guid bookingId, GeneratePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/bookings/{bookingId}/payment-instructions", input, Json.GeneratePaymentInstructionsDto, idempotencyKey, HttpStatusCode.Created, ct).ConfigureAwait(false);
    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Regenerate(Guid bookingId, Guid id, GeneratePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/bookings/{bookingId}/payment-instructions/{id}/regenerate", input, Json.GeneratePaymentInstructionsDto, idempotencyKey, HttpStatusCode.Created, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Approve(Guid id, UpdatePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/{id}/payment-instructions/approve", input, Json.UpdatePaymentInstructionsDto, idempotencyKey, HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Finalize(Guid id, UpdatePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/{id}/payment-instructions/finalize", input, Json.UpdatePaymentInstructionsDto, idempotencyKey, HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> WithdrawApproval(Guid id, UpdatePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/{id}/payment-instructions/withdraw-approval", input, Json.UpdatePaymentInstructionsDto, idempotencyKey, HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Void(Guid id, UpdatePaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/{id}/payment-instructions/void", input, Json.UpdatePaymentInstructionsDto, idempotencyKey, HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetPaymentInstructionDto>> Review(Guid id, ReviewPaymentInstructionsDto input, string idempotencyKey, CancellationToken ct) =>
        await Send($"{Prefix}/{id}/payment-instructions/review", input, Json.ReviewPaymentInstructionsDto, idempotencyKey, HttpStatusCode.OK, ct).ConfigureAwait(false);

    private async Task<HttpOutcome<GetPaymentInstructionDto>> Send<T>(string route, T input, JsonTypeInfo<T> type, string key, HttpStatusCode expected, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (_latestReviewOnly)
        {
            route += "?latestReviewOnly=true";
        }
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(route, UriKind.Relative)) { Content = JsonContent.Create(input, type) };
        request.Headers.Add(ContractConstants.IdempotencyKeyHeaderName, key);
        return await HttpOutcomeMapper.Send(httpClient, request, expected, Json.GetPaymentInstructionDto, Validation, ct).ConfigureAwait(false);
    }
}
