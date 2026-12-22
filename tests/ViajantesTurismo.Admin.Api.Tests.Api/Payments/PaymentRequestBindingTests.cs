using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class PaymentRequestBindingTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Malformed_receipts_return_bad_request_without_executing_financial_commands(string environment)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);
        var sender = new PaymentEndpointSender { ResultId = Guid.CreateVersion7() };
        await using var payments = PaymentsApiScenario.WithFakes(sender, new PaymentAccountQueryProbe(), environment: environment);
        payments.UseOperationKey();
        using var input = new StringContent("{", Encoding.UTF8, "application/json");

        // Act
        using var response = await payments.Client.PostAsync(new Uri($"/api/v1/bookings/{Guid.CreateVersion7()}/finances/receipts", UriKind.Relative),
            input, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        sender.Calls.ShouldBe(0);
    }
}
