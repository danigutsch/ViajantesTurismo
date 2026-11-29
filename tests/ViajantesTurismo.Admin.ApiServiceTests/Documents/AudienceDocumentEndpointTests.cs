using Microsoft.AspNetCore.Http;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Documents;

/// <summary>Covers the partner briefing and tour presentation generation routes for a sole Admin principal.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class AudienceDocumentEndpointTests
{
    [Theory]
    [InlineData("partner-briefing")]
    [InlineData("tour-presentation")]
    public async Task A_sole_admin_generating_for_a_missing_source_gets_not_found_and_no_write(string document)
    {
        // Arrange
        var sourceId = Guid.CreateVersion7();
        var route = document == "partner-briefing"
            ? $"/api/v1/documents/bookings/{sourceId}/partner-briefings"
            : $"/api/v1/documents/tours/{sourceId}/presentations";
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AudienceDocumentTestHost.Create(auditStore, unitOfWork, new UnstartedDocumentIdempotencyStore());
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(route, UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N")).ShouldBeTrue();

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var problem = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        problem.ShouldNotContain(sourceId.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("bookings", "partner-briefings")]
    [InlineData("tours", "presentations")]
    public async Task An_unavailable_locale_is_rejected_before_any_source_read_or_write(string scope, string documents)
    {
        // Arrange
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        var idempotencyStore = new UnstartedDocumentIdempotencyStore();
        await using var factory = AudienceDocumentTestHost.Create(auditStore, unitOfWork, idempotencyStore);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            HttpMethod.Post, new Uri($"/api/v1/documents/{scope}/{Guid.CreateVersion7()}/{documents}?locale=pt-BR", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "locale-key").ShouldBeTrue();

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.ShouldNotBeNull().Errors.Keys.ShouldBe(["locale"]);
        idempotencyStore.RequestedOperations.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
