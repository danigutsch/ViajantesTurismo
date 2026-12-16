using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers the mediated download of a finalized artifact and the audit of each attempt.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentDownloadOutcomeTests
{
    [Fact]
    public async Task A_finalized_artifact_downloads_as_a_sandboxed_uncached_attachment_and_is_audited()
    {
        // Arrange
        byte[] artifact = [.. "<html>sealed</html>"u8];
        var store = LifecycleDocumentStore.Finalized(artifact);
        var revision = store.Revision;
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = DocumentOutcomeTestData.CreateHost(
            DocumentOutcomeTestData.Document(revision.Id, revision.Number), new FixedOutcomeSender(ResultStatus.Ok), auditStore, store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/documents/{revision.Id}/download", UriKind.Relative), ct);
        var content = await response.Content.ReadAsByteArrayAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        content.ShouldBe(artifact);
        response.Content.Headers.ContentDisposition.ShouldNotBeNull().FileName.ShouldBe(revision.Artifact.ShouldNotBeNull().Name);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Pragma.ToString().ShouldBe("no-cache");
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem().ShouldBe(DocumentArtifactDelivery.ContentSecurityPolicy);
        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(DocumentAuditOperation.Download);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(store.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
    }

    [Fact]
    public async Task Downloading_a_draft_is_a_conflict_audited_against_the_known_document()
    {
        // Arrange
        var store = LifecycleDocumentStore.Draft();
        var readModel = DocumentOutcomeTestData.Document(store.Revision.Id, revision: 4);
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = DocumentOutcomeTestData.CreateHost(readModel, new FixedOutcomeSender(ResultStatus.Ok), auditStore, store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/documents/{readModel.Id}/download", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(DocumentAuditOperation.Download);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ArtifactUnavailable);
        audit.DocumentId.ShouldBe(readModel.Id);
        audit.BookingId.ShouldBe(readModel.BookingId);
        audit.DocumentRevision.ShouldBe(4);
    }

    [Fact]
    public async Task A_refused_download_whose_rejection_cannot_be_audited_is_a_server_side_failure()
    {
        // Arrange
        var store = LifecycleDocumentStore.Draft();
        var readModel = DocumentOutcomeTestData.Document(store.Revision.Id, revision: 0);
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = DocumentOutcomeTestData.CreateHost(readModel, new FixedOutcomeSender(ResultStatus.Ok), auditStore, store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/documents/{readModel.Id}/download", UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body.Contains(ResultHttpExtensions.ServiceUnavailableDetail, StringComparison.Ordinal).ShouldBeTrue();
        body.Contains("The document revision is invalid.", StringComparison.Ordinal).ShouldBeFalse();
        auditStore.Records.ShouldBeEmpty();
    }
}
