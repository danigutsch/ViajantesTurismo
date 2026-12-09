using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Guards that payment operations which record an actor refuse a caller whose token names no subject.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class PaymentSubjectRequirementTests
{
    [Theory]
    [InlineData("GET", "/api/v1/bookings/{id}/finances/details")]
    [InlineData("GET", "/api/v1/bookings/{id}/finances/projection/details")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/schedules")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/schedules/{id}/approve")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/quotes")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/quotes/{id}/approve")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/receipts")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/receipts/{id}/reconciliations")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/reconciliations/{id}/approve")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/receipts/{id}/allocations")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/allocation-releases")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/receipts/{id}/reversals")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/receipts/{id}/refunds")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/refunds/{id}/approve")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/refunds/{id}/corrections")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/records/{id}/review")]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/records/{id}/withdraw-approval")]
    [InlineData("GET", "/api/v1/payment-accounts/{id}/recipient")]
    [InlineData("POST", "/api/v1/payment-accounts")]
    [InlineData("PUT", "/api/v1/payment-accounts/{id}")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/verify")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/review")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/retire")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/withdraw-verification")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions/{id}/regenerate")]
    [InlineData("POST", "/api/v1/documents/{id}/payment-instructions/approve")]
    [InlineData("POST", "/api/v1/documents/{id}/payment-instructions/finalize")]
    [InlineData("POST", "/api/v1/documents/{id}/payment-instructions/withdraw-approval")]
    [InlineData("POST", "/api/v1/documents/{id}/payment-instructions/void")]
    [InlineData("POST", "/api/v1/documents/{id}/payment-instructions/review")]
    public async Task A_caller_without_a_subject_is_unauthorized_and_reaches_no_payment_workflow(string method, string template)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var queries = new PaymentAccountQueryProbe();
        var finances = new BookingFinancialPageQueryProbe();
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), queries);
                services.AddSingleton<SharedKernel.Mediator.ISender>(sender);
                services.AddSingleton<Application.Payments.IPaymentFinancialQueryService>(finances);
                SubjectClaimRewriter.Apply(services, subject: null);
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using var request = PaymentRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var noStore = response.Headers.CacheControl?.NoStore;
        noStore.ShouldBe(true);
        sender.Requests.ShouldBeEmpty();
        queries.SensitiveReads.ShouldBe(0);
        finances.Read.ShouldBeNull();
    }
}
