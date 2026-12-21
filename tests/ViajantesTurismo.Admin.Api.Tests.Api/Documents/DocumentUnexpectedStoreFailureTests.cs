using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers that only the known race families are reported as conflicts; any other store failure stays a server error.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentUnexpectedStoreFailureTests
{
    [Theory]
    [InlineData("/review")]
    [InlineData("/regenerate")]
    public async Task A_store_failure_that_is_not_a_known_race_is_a_server_error_and_is_not_audited_as_a_conflict(string suffix)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.UseDocumentCommandDoubles(new ThrowingDocumentStore(new InvalidOperationException("Synthetic store failure.")), new MissingDocumentServices(), auditStore, new FakeUnitOfWork());
        });
        using var client = factory.CreateClientAs("Admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/v1/documents/{documentId}{suffix}", UriKind.Relative));
        request.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        body.ShouldNotContain("Synthetic store failure.", StringComparison.Ordinal);
        auditStore.Records.ShouldBeEmpty();
    }
}
