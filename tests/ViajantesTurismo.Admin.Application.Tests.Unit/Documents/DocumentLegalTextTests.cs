using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLegalTextTests
{
    [Theory]
    [InlineData("", "Heading", "Text", "legalClauseId")]
    [InlineData("Cancellation", "Heading", "Text", "legalClauseId")]
    [InlineData("cancellation_terms", "Heading", "Text", "legalClauseId")]
    [InlineData("cancellation", " ", "Text", "legalClauseHeading")]
    [InlineData("cancellation", "Heading", "", "legalClauseText")]
    public void A_clause_requires_a_lowercase_identifier_a_heading_and_text(
        string id, string heading, string text, string expectedField)
    {
        // Act
        var result = DocumentLegalClause.Create(id, heading, text);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Fact]
    public void A_clause_rejects_an_identifier_heading_or_text_above_its_limit()
    {
        // Arrange
        var longestId = new string('a', DocumentLimits.MaxFieldIdLength - DocumentLegalClause.FieldIdPrefix.Length);

        // Act
        var longest = DocumentLegalClause.Create(longestId, "Heading", "Text");
        var idTooLong = DocumentLegalClause.Create(longestId + "a", "Heading", "Text");
        var headingTooLong = DocumentLegalClause.Create("a", new string('h', DocumentLimits.MaxFieldLabelLength + 1), "Text");
        var textTooLong = DocumentLegalClause.Create("a", "Heading", new string('t', DocumentLimits.MaxLegalClauseTextLength + 1));

        // Assert
        longest.Value.FieldId.ShouldBe($"legal-clause-{longestId}");
        idTooLong.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalClauseId"]);
        headingTooLong.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalClauseHeading"]);
        textTooLong.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalClauseText"]);
    }

    [Theory]
    [InlineData("", "en", "BR-en-1", "Legal terms", "legalTextJurisdiction")]
    [InlineData("br", "en", "BR-en-1", "Legal terms", "legalTextJurisdiction")]
    [InlineData("BRA", "en", "BR-en-1", "Legal terms", "legalTextJurisdiction")]
    [InlineData("BR", "pt_BR", "BR-en-1", "Legal terms", "legalTextLocale")]
    [InlineData("BR", "en", "", "Legal terms", "legalTextVersion")]
    [InlineData("BR", "en", "BR en 1", "Legal terms", "legalTextVersion")]
    [InlineData("BR", "en", "BR-en-1", " ", "legalTextHeading")]
    public void Legal_text_requires_a_jurisdiction_a_locale_a_version_identifier_and_a_heading(
        string jurisdiction, string locale, string version, string heading, string expectedField)
    {
        // Act
        var result = DocumentLegalText.Create(
            jurisdiction, locale, version, heading, [DocumentLegalTextTestData.Clause("governing-law")], DocumentLegalTextApprovalState.CounselApproved);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Fact]
    public void Legal_text_requires_distinct_clauses_a_known_approval_state_and_a_bounded_version()
    {
        // Act
        var noClauses = DocumentLegalTextTestData.Create(clauses: []);
        var duplicateClauses = DocumentLegalTextTestData.Create(
            clauses: [DocumentLegalTextTestData.Clause("liability"), DocumentLegalTextTestData.Clause("liability")]);
        var unknownState = DocumentLegalTextTestData.Create(approvalState: (DocumentLegalTextApprovalState)99);
        var versionTooLong = DocumentLegalTextTestData.Create(version: new string('1', DocumentLimits.MaxLegalTextVersionLength + 1));

        // Assert
        noClauses.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalTextClauses"]);
        duplicateClauses.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalTextClauses"]);
        unknownState.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalTextApprovalState"]);
        versionTooLong.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalTextVersion"]);
    }

    [Theory]
    [InlineData(DocumentLegalTextApprovalState.NotApproved, false, "Not approved")]
    [InlineData(DocumentLegalTextApprovalState.PlaceholderPendingCounselReview, true, "Pending counsel review")]
    [InlineData(DocumentLegalTextApprovalState.CounselApproved, true, "Counsel approved")]
    public void Only_an_approved_placeholder_or_counsel_approved_text_can_generate_contracts(
        DocumentLegalTextApprovalState state, bool canGenerate, string reviewStatus)
    {
        // Act
        var legalText = DocumentLegalTextTestData.Create(approvalState: state).Value;

        // Assert
        legalText.IsApprovedForGeneration.ShouldBe(canGenerate);
        legalText.ReviewStatus.ShouldBe(reviewStatus);
    }

    [Fact]
    public void The_clause_set_digest_identifies_the_exact_clause_identifiers_headings_text_and_order()
    {
        // Arrange
        var first = DocumentLegalTextTestData.Clause("liability");
        var second = DocumentLegalTextTestData.Clause("governing-law");
        var changed = DocumentLegalClause.Create("governing-law", "Governing law", "Changed text.").Value;

        // Act
        var original = DocumentLegalTextTestData.Create(clauses: [first, second]).Value;
        var same = DocumentLegalTextTestData.Create(version: "BR-en-2", clauses: [first, second]).Value;
        var reordered = DocumentLegalTextTestData.Create(clauses: [second, first]).Value;
        var edited = DocumentLegalTextTestData.Create(clauses: [first, changed]).Value;

        // Assert
        original.ClauseSetSha256.Length.ShouldBe(64);
        original.ClauseSetSha256.All(char.IsAsciiHexDigitLower).ShouldBeTrue();
        same.ClauseSetSha256.ShouldBe(original.ClauseSetSha256);
        reordered.ClauseSetSha256.ShouldNotBe(original.ClauseSetSha256);
        edited.ClauseSetSha256.ShouldNotBe(original.ClauseSetSha256);
        original.DeclaresField("legal-clause-liability").ShouldBeTrue();
        original.DeclaresField("liability").ShouldBeFalse();
    }
}
