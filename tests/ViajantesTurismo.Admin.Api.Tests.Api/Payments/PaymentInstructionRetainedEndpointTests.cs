using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Covers how the instruction endpoints answer for a retained instruction: masked reads, review pages and completed commands.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class PaymentInstructionRetainedEndpointTests
{
    [Theory]
    [InlineData("", "paymentReference")]
    [InlineData("/reviews", "items")]
    public async Task A_retained_instruction_and_its_reviews_are_read_without_the_full_recipient_account(string suffix, string expectedMember)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var documentId = Guid.CreateVersion7();
        var snapshot = RetainedPaymentInstruction.Snapshot(documentId);
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, new PaymentEndpointSender(), new PaymentAccountQueryProbe());
                services.RemoveAll<IPaymentInstructionStore>();
                services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
                services.RemoveAll<IDocumentQueryService>();
                services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(RetainedPaymentInstruction.Document(documentId, snapshot.Terms.BookingId)));
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(new Uri("/api/v1/documents/" + documentId + "/payment-instructions" + suffix, UriKind.Relative), ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var body = JsonDocument.Parse(text);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.RootElement.TryGetProperty(expectedMember, out _).ShouldBeTrue();
        text.ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
        var assertionTarget = response.Headers.CacheControl?.NoStore;
        assertionTarget.ShouldNotBeNull().ShouldBeTrue();
    }

    [Theory]
    [InlineData("approve", 200, HttpStatusCode.OK)]
    [InlineData("review", 200, HttpStatusCode.OK)]
    [InlineData("approve", 409, HttpStatusCode.Conflict)]
    [InlineData("approve", 404, HttpStatusCode.NotFound)]
    [InlineData("approve", 400, HttpStatusCode.BadRequest)]
    [InlineData("approve", 503, HttpStatusCode.InternalServerError)]
    public async Task A_lifecycle_command_on_a_retained_instruction_answers_with_the_instruction_or_its_rejection(string operation, int outcome, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var documentId = Guid.CreateVersion7();
        var snapshot = RetainedPaymentInstruction.Snapshot(documentId);
        var sender = new PaymentEndpointSender { ResultId = documentId, Status = outcome };
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, sender, new PaymentAccountQueryProbe());
                services.RemoveAll<IPaymentInstructionStore>();
                services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
                services.RemoveAll<IDocumentQueryService>();
                services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(RetainedPaymentInstruction.Document(documentId, snapshot.Terms.BookingId)));
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        var json = operation == "review"
            ? """{"expectedDocumentVersion":3,"changesRequested":false}"""
            : """{"expectedDocumentVersion":3,"reason":21,"confirmed":true}""";
        using var input = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(new Uri("/api/v1/documents/" + documentId + "/payment-instructions/" + operation, UriKind.Relative), input, ct);
        var text = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(expected);
        sender.Calls.ShouldBe(1);
        text.Contains(RetainedPaymentInstruction.Reference, StringComparison.Ordinal).ShouldBe(expected == HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_generated_instruction_is_answered_as_created_at_its_own_address(bool regenerate)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var documentId = Guid.CreateVersion7();
        var snapshot = RetainedPaymentInstruction.Snapshot(documentId);
        var sender = new PaymentEndpointSender { ResultId = documentId };
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, sender, new PaymentAccountQueryProbe());
                services.RemoveAll<IPaymentInstructionStore>();
                services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
                services.RemoveAll<IDocumentQueryService>();
                services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(RetainedPaymentInstruction.Document(documentId, snapshot.Terms.BookingId)));
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        var path = "/api/v1/documents/bookings/" + snapshot.Terms.BookingId + "/payment-instructions" + (regenerate ? "/" + Guid.CreateVersion7() + "/regenerate" : "");
        using var input = new StringContent(
            """{"expectedVersion":2,"accountId":"11111111-1111-1111-1111-111111111111","expectedAccountVersion":1,"installmentIds":[]}""", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(new Uri(path, UriKind.Relative), input, ct);
        var text = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe("/api/v1/documents/" + documentId + "/payment-instructions");
        text.ShouldContain(RetainedPaymentInstruction.Reference, StringComparison.Ordinal);
        sender.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task A_completed_lifecycle_command_whose_instruction_can_no_longer_be_read_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var documentId = Guid.CreateVersion7();
        var snapshot = RetainedPaymentInstruction.Snapshot(documentId);
        var sender = new PaymentEndpointSender { ResultId = documentId };
        await using var factory = AdminApiTestHost.Create(
            services =>
            {
                PaymentEndpointServices.Configure(services, sender, new PaymentAccountQueryProbe());
                services.RemoveAll<IPaymentInstructionStore>();
                services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
                services.RemoveAll<IDocumentQueryService>();
                services.AddSingleton<IDocumentQueryService>(new MissingDocumentServices());
            },
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using var input = new StringContent("""{"expectedDocumentVersion":3,"reason":21,"confirmed":true}""", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(new Uri("/api/v1/documents/" + documentId + "/payment-instructions/approve", UriKind.Relative), input, ct);
        var text = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        text.ShouldContain("Payment instruction not found.", StringComparison.Ordinal);
        sender.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Generating_an_instruction_while_its_sources_are_unavailable_is_service_unavailable()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var sender = new PaymentEndpointSender { Status = 503 };
        await using var factory = AdminApiTestHost.Create(
            services => PaymentEndpointServices.Configure(services, sender, new PaymentAccountQueryProbe()),
            configureConfiguration: configuration => configuration["Payments:Enabled"] = "true");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using var input = new StringContent(
            """{"expectedVersion":2,"accountId":"11111111-1111-1111-1111-111111111111","expectedAccountVersion":1,"installmentIds":[]}""", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(new Uri("/api/v1/documents/bookings/" + Guid.CreateVersion7() + "/payment-instructions", UriKind.Relative), input, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        sender.Calls.ShouldBe(1);
    }
}
