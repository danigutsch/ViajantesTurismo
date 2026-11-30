using System.Text.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Documents;

/// <summary>Covers how the document read route tells a sole Admin that a restored document must be regenerated.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentRegenerationNoticeEndpointTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_sole_admin_reads_whether_the_document_must_be_regenerated(bool requiresRegeneration)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var document = new GetDocumentDto
        {
            Id = Guid.CreateVersion7(),
            BookingId = Guid.CreateVersion7(),
            Revision = 2,
            TemplateId = "tour-service-contract",
            TemplateVersion = "1",
            SourceVersion = "SOURCE-VERSION",
            Status = DocumentStatusDto.Approved,
            Fields = [],
            CreatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
            HasFinalizedArtifact = false,
            RequiresRegeneration = requiresRegeneration
        };
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(document));
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), ct);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var read = await response.Content.ReadFromJsonAsync<GetDocumentDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        body.RootElement.GetProperty("requiresRegeneration").GetBoolean().ShouldBe(requiresRegeneration);
        read.ShouldNotBeNull().RequiresRegeneration.ShouldBe(requiresRegeneration);
    }
}
