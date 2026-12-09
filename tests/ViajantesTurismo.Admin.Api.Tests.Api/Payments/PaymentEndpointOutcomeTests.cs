using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Covers how payment endpoints answer missing records, missing operation keys and outcomes no handler should produce.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class PaymentEndpointOutcomeTests
{
    [Theory]
    [InlineData("POST", "/api/v1/bookings/{id}/finances/schedules")]
    [InlineData("POST", "/api/v1/payment-accounts")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions/{id}/regenerate")]
    public async Task An_outcome_no_payment_handler_should_produce_is_a_server_error(string method, string template)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Forbidden);
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), new PaymentAccountQueryProbe());
                services.AddSingleton<ISender>(sender);
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using var request = PaymentRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        sender.Requests.ShouldHaveSingleItem();
        body.Contains(FixedOutcomeResults.Detail, StringComparison.Ordinal).ShouldBeFalse();
    }

    [Theory]
    [InlineData("POST", "/api/v1/payment-accounts")]
    [InlineData("PUT", "/api/v1/payment-accounts/{id}")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/verify")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/review")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/retire")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/withdraw-verification")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions/{id}/regenerate")]
    public async Task A_payment_command_without_an_operation_key_is_rejected_before_it_is_sent(string method, string template)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), new PaymentAccountQueryProbe());
                services.AddSingleton<ISender>(sender);
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = PaymentRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.ShouldNotBeNull().Errors[ContractConstants.IdempotencyKeyHeaderName].ShouldHaveSingleItem().ShouldBe("A valid Idempotency-Key is required.");
        sender.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("POST", "/api/v1/payment-accounts", "Payment account not found.")]
    [InlineData("POST", "/api/v1/payment-accounts/{id}/retire", "Payment account not found.")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions", "Payment instruction not found.")]
    [InlineData("POST", "/api/v1/documents/bookings/{id}/payment-instructions/{id}/regenerate", "Payment instruction not found.")]
    public async Task A_completed_command_whose_record_can_no_longer_be_read_is_not_found(string method, string template, string expectedTitle)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), new PaymentAccountQueryProbe());
                services.AddSingleton<ISender>(sender);
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using var request = PaymentRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        problem.ShouldNotBeNull().Title.ShouldBe(expectedTitle);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("", true, HttpStatusCode.OK, 0)]
    [InlineData("", false, HttpStatusCode.NotFound, 0)]
    [InlineData("/details", true, HttpStatusCode.OK, 1)]
    [InlineData("/details", false, HttpStatusCode.NotFound, 1)]
    [InlineData("/projection", false, HttpStatusCode.NotFound, 0)]
    [InlineData("/projection/details", false, HttpStatusCode.NotFound, 1)]
    [InlineData("/projection/details?pageSize=0", true, HttpStatusCode.BadRequest, 0)]
    public async Task Financial_reads_answer_for_the_booking_and_record_who_read_evidence(
        string suffix, bool known, HttpStatusCode expectedStatus, int expectedEvidenceReads)
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var queries = new FixedBookingFinancialQuery(known ? bookingId : null);
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                services.RemoveAll<IPaymentFinancialQueryService>();
                services.AddSingleton<IPaymentFinancialQueryService>(queries);
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/bookings/{bookingId}/finances{suffix}", UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        queries.EvidenceActors.Count.ShouldBe(expectedEvidenceReads);
        queries.EvidenceActors.All(actor => actor == "test-user").ShouldBeTrue();
        if (expectedStatus == HttpStatusCode.OK)
        {
            using var json = JsonDocument.Parse(body);
            json.RootElement.GetProperty("bookingId").GetGuid().ShouldBe(bookingId);
            json.RootElement.GetProperty("version").GetInt64().ShouldBe(7);
        }
    }

    [Theory]
    [InlineData("", HttpStatusCode.NotFound)]
    [InlineData("/reviews", HttpStatusCode.NotFound)]
    [InlineData("/reviews?page=2&pageSize=100", HttpStatusCode.NotFound)]
    [InlineData("/reviews?pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("/reviews?pageSize=101", HttpStatusCode.BadRequest)]
    public async Task Reading_an_instruction_that_was_never_generated_is_not_found_and_review_pages_are_bounded(string suffix, HttpStatusCode expectedStatus)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            services => PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), new PaymentAccountQueryProbe()),
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/documents/{Guid.CreateVersion7()}/payment-instructions{suffix}", UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        var noStore = response.Headers.CacheControl?.NoStore;
        noStore.ShouldBe(true);
        if (expectedStatus == HttpStatusCode.BadRequest)
        {
            using var json = JsonDocument.Parse(body);
            json.RootElement.GetProperty("errors").GetProperty("pageSize")[0].GetString().ShouldBe("Page size must be between 1 and 100.");
        }
    }
}
