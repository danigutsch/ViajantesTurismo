using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Documents;

/// <summary>
/// Covers what the Admin API tells a sole Admin about a document whose lineage the restore replay marked for regeneration,
/// and that the Admin completes the regeneration alone.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Collection(IsolatedSystemStackGroup.Name)]
[TestScope(TestScope.Integration)]
public sealed class DocumentRegenerationNoticeApiTests(DocumentApiFixture fixture) : IClassFixture<DocumentApiFixture>
{
    [Fact]
    public async Task A_marked_document_reports_the_regeneration_requirement_until_the_regenerated_revision_is_finalized()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (_, documents, generated) = await DocumentApiTestSetup.CreateGeneratedDocument(fixture, "regeneration-notice", ct);
        var reviewed = await documents.BeginReview(generated.Id, ct).RequireSucceededValue();
        var marked = await fixture.MarkDocumentForRegeneration(generated.Id, ct);

        // Act
        var read = await documents.GetDocumentById(generated.Id, ct).RequireSucceededValue();
        var approved = await documents.Approve(generated.Id, ct).RequireSucceededValue();
        var refused = await documents.Finalize(generated.Id, ct);
        var regenerated = await documents.Regenerate(generated.Id, Guid.CreateVersion7().ToString("N"), ct).RequireSucceededValue();
        var lostAfterRegeneration = await documents.GetDocumentById(generated.Id, ct).RequireSucceededValue();
        _ = await documents.BeginReview(regenerated.Id, ct).RequireSucceededValue();
        _ = await documents.Approve(regenerated.Id, ct).RequireSucceededValue();
        var finalized = await documents.Finalize(regenerated.Id, ct).RequireSucceededValue();
        var lostAfterFinalization = await documents.GetDocumentById(generated.Id, ct).RequireSucceededValue();

        // Assert
        generated.RequiresRegeneration.ShouldBeFalse();
        reviewed.RequiresRegeneration.ShouldBeFalse();
        marked.ShouldBe(1);

        // The read model and the response of every later command name the requirement, and finalization is refused.
        read.RequiresRegeneration.ShouldBeTrue();
        approved.RequiresRegeneration.ShouldBeTrue();
        refused.Kind.ShouldBe(HttpOutcomeKind.Conflict);

        // The regenerated revision carries no requirement; the lost one keeps it until the new revision is finalized.
        regenerated.Revision.ShouldBe(generated.Revision + 1);
        regenerated.RequiresRegeneration.ShouldBeFalse();
        lostAfterRegeneration.RequiresRegeneration.ShouldBeTrue();
        finalized.Status.ShouldBe(DocumentStatusDto.Finalized);
        finalized.RequiresRegeneration.ShouldBeFalse();
        lostAfterFinalization.RequiresRegeneration.ShouldBeFalse();
    }
}
