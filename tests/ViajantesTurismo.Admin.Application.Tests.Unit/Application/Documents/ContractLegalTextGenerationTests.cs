using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractLegalTextGenerationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Generation_refuses_with_a_validation_result_when_no_approved_legal_text_exists(bool hasPendingText)
    {
        // Arrange
        var legalText = hasPendingText
            ? DocumentLegalTextTestData.Create(approvalState: DocumentLegalTextApprovalState.NotApproved).Value
            : null;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var (handler, store, unitOfWork) = ContractLegalTextTestData.GenerateHandler(
            ContractLegalTextTestData.Sources(tourData), tourData, ContractLegalTextTestData.RegistryWith(legalText));
        var command = ContractLegalTextTestData.VersionOneCommand(tourData.BookingId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalText"]);
        store.AddedLineages.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        DocumentAuditRecord.Create(
            "admin", null, tourData.BookingId, null, DocumentAuditOperation.Generate, DocumentAuditOutcome.Rejected,
            audit.ReasonCode, "correlation", TimeProvider.System.GetUtcNow().UtcDateTime).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void The_contract_factory_refuses_a_template_without_approved_legal_text_for_generation_and_regeneration()
    {
        // Arrange
        var template = DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Approved, legalText: null);
        var branding = DocumentBrandingSnapshotFactory.FromProjection(
            DocumentBrandingTestData.ProjectionMatching(DocumentDraftTestData.CreateBrandingSettings(), 1));

        // Act
        var result = ContractDocumentDraftFactory.Create(DtoBuilders.BuildBookingDto(), DtoBuilders.BuildTourDto(), template, branding);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalText"]);
    }

    [Fact]
    public async Task A_single_admin_generates_a_contract_whose_required_clauses_follow_the_fields_and_cannot_be_edited()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var (generate, store, unitOfWork) = ContractDraftRequiredSourceTestData.CreateHandler(
            ContractLegalTextTestData.Sources(tourData), tourData);
        var soleAdmin = DocumentAuditTestData.CreateContext();
        var beginReview = new BeginDocumentReviewCommandHandler(store, unitOfWork, TimeProvider.System);
        var updateField = new UpdateDocumentFieldCommandHandler(store, unitOfWork, TimeProvider.System);
        var legalText = DocumentTemplates.TourServiceContract.LegalText.ShouldNotBeNull();
        var clause = legalText.Clauses[0];

        // Act
        var generated = await generate.Handle(
            new GenerateContractDraftCommand(tourData.BookingId, soleAdmin, IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            ct);
        var reviewed = await beginReview.Handle(new BeginDocumentReviewCommand(generated.Value, soleAdmin), ct);
        var editCommand = new UpdateDocumentFieldCommand(generated.Value, clause.FieldId, "Staff wording", soleAdmin);
        var edited = await updateField.Handle(editCommand, ct);

        // Assert
        generated.IsSuccess.ShouldBeTrue();
        reviewed.IsSuccess.ShouldBeTrue();
        edited.Status.ShouldBe(ResultStatus.Conflict);
        edited.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.FieldIsNotEditable(clause.FieldId).ErrorDetails?.Detail);
        editCommand.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        var fields = store.Documents[generated.Value].Fields.OrderBy(field => field.SortOrder).ToList();
        fields.TakeLast(legalText.Clauses.Count).Select(field => field.FieldId)
            .ShouldBe(legalText.Clauses.Select(item => item.FieldId));
        var clauseField = fields.ShouldHaveSingleItem(field => field.FieldId == clause.FieldId);
        clauseField.IsEditable.ShouldBeFalse();
        clauseField.StaffOverride.ShouldBeNull();
        clauseField.RenderedValue.ShouldBe(clause.Text);
    }
}
