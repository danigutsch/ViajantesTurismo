using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.ContractTests.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class PaymentListApiClientTests
{
    [Fact]
    public async Task Payment_accounts_are_listed_from_the_payment_accounts_route()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = ContractHttp.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttp.JsonResponse("[]");
        });
        var sut = new PaymentAccountsApiClient(httpClient);

        // Act
        var outcome = await sut.List(TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/payment-accounts");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Payment_instructions_are_listed_for_the_requested_booking()
    {
        // Arrange
        var bookingId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var requestPath = string.Empty;
        using var httpClient = ContractHttp.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttp.JsonResponse("[]");
        });
        var sut = new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await sut.ListForBooking(bookingId, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe($"/api/v1/documents/bookings/{bookingId}/payment-instructions");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_payment_instruction_with_a_malformed_body_is_not_reported_as_found()
    {
        // Arrange
        var id = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var requestPath = string.Empty;
        using var httpClient = ContractHttp.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttp.JsonResponse("[]");
        });
        var sut = new PaymentInstructionsApiClient(httpClient);

        // Act
        var outcome = await sut.GetById(id, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe($"/api/v1/documents/{id}/payment-instructions");
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }
}
