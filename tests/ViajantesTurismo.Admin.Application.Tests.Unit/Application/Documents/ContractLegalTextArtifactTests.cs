using ViajantesTurismo.Admin.Testing.Builders;
using System.Net;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractLegalTextArtifactTests
{
    [Fact]
    public async Task The_finalized_artifact_records_the_template_jurisdiction_legal_text_version_clause_set_and_review_status()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var template = DocumentTemplates.TourServiceContract;
        var legalText = template.LegalText.ShouldNotBeNull();
        var draft = ContractLegalTextTestData.ApprovedDocument(template, now);
        var handler = ContractLegalTextTestData.FinalizeHandler(draft, DocumentTemplates.Registry);

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(draft.Latest().Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var html = Encoding.UTF8.GetString(draft.GetFacts(draft.Latest().Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().Span);
        html.ShouldContain(WebUtility.HtmlEncode(legalText.SectionHeading), StringComparison.Ordinal);
        html.ShouldContain("Legal text evidence", StringComparison.Ordinal);
        html.ShouldContain("tour-service-contract version 1", StringComparison.Ordinal);
        html.ShouldContain(">BR<", StringComparison.Ordinal);
        html.ShouldContain(legalText.Version, StringComparison.Ordinal);
        html.ShouldContain(legalText.ClauseSetSha256, StringComparison.Ordinal);
        html.ShouldContain(string.Join(", ", legalText.Clauses.Select(clause => clause.Id)), StringComparison.Ordinal);
        html.ShouldContain("Pending counsel review", StringComparison.Ordinal);
        foreach (var clause in legalText.Clauses)
        {
            html.ShouldContain(WebUtility.HtmlEncode(clause.Heading), StringComparison.Ordinal);
            var clauseTextOccurrences = html.Split(WebUtility.HtmlEncode(clause.Text)).Length - 1;
            clauseTextOccurrences.ShouldBe(1);
        }
    }

    [Fact]
    public async Task A_finalized_artifact_keeps_its_legal_text_version_and_clauses_after_a_newer_version_is_approved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var first = ContractLegalTextTestData.LiabilityText("BR-en-1", "Original liability wording.");
        var second = ContractLegalTextTestData.LiabilityText("BR-en-2", "Revised liability wording.");
        var before = ContractLegalTextTestData.RegistryWith(first);
        var after = ContractLegalTextTestData.BumpedRegistry(first, second);
        var finalized = ContractLegalTextTestData.ApprovedDocument(before.Find(DocumentTemplates.TourServiceContractId, "1")!, now);
        (await ContractLegalTextTestData.FinalizeHandler(finalized, before)
            .Handle(new FinalizeDocumentCommand(finalized.Latest().Id, DocumentAuditTestData.CreateContext()), ct)).IsSuccess.ShouldBeTrue();
        var sealedArtifact = finalized.GetFacts(finalized.Latest().Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray();
        var stale = ContractLegalTextTestData.ApprovedDocument(before.Find(DocumentTemplates.TourServiceContractId, "1")!, now);
        var current = ContractLegalTextTestData.ApprovedDocument(after.Find(DocumentTemplates.TourServiceContractId, "2")!, now);

        // Act
        var rerendered = DocumentArtifactRenderer.Render(finalized.Latest().Content, ct);
        var staleResult = await ContractLegalTextTestData.FinalizeHandler(stale, after)
            .Handle(new FinalizeDocumentCommand(stale.Latest().Id, DocumentAuditTestData.CreateContext()), ct);
        var currentResult = await ContractLegalTextTestData.FinalizeHandler(current, after)
            .Handle(new FinalizeDocumentCommand(current.Latest().Id, DocumentAuditTestData.CreateContext()), ct);

        // Assert
        var sealedHtml = Encoding.UTF8.GetString(sealedArtifact);
        sealedHtml.ShouldContain("BR-en-1", StringComparison.Ordinal);
        sealedHtml.ShouldContain(first.ClauseSetSha256, StringComparison.Ordinal);
        sealedHtml.ShouldContain("Original liability wording.", StringComparison.Ordinal);
        sealedHtml.ShouldNotContain("BR-en-2", StringComparison.Ordinal);
        sealedHtml.ShouldNotContain("Revised liability wording.", StringComparison.Ordinal);
        finalized.GetFacts(finalized.Latest().Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(sealedArtifact);
        rerendered.Value.Content.ShouldBe(sealedArtifact);
        staleResult.Status.ShouldBe(ResultStatus.Conflict);
        staleResult.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails?.Detail);
        currentResult.IsSuccess.ShouldBeTrue();
        var currentHtml = Encoding.UTF8.GetString(current.GetFacts(current.Latest().Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().Span);
        currentHtml.ShouldContain("BR-en-2", StringComparison.Ordinal);
        currentHtml.ShouldContain(second.ClauseSetSha256, StringComparison.Ordinal);
        currentHtml.ShouldContain("Revised liability wording.", StringComparison.Ordinal);
        currentHtml.ShouldNotContain("Original liability wording.", StringComparison.Ordinal);
    }
}
