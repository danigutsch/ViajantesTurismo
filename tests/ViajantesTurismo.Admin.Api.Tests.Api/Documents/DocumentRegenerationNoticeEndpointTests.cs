using System.Text.Json;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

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
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 2) with
        {
            RequiresRegeneration = requiresRegeneration
        };
        await using var api = DocumentApiScenario.Reading(document, new CapturingDocumentAuditStore());

        // Act
        using var response = await api.Client.GetAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), ct);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var read = await response.Content.ReadFromJsonAsync<GetDocumentDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        body.RootElement.GetProperty("requiresRegeneration").GetBoolean().ShouldBe(requiresRegeneration);
        read.ShouldNotBeNull().RequiresRegeneration.ShouldBe(requiresRegeneration);
    }
}
