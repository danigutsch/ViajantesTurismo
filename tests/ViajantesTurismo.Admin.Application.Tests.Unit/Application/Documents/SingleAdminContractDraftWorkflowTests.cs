using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class SingleAdminContractDraftWorkflowTests
{
    [Fact]
    public async Task One_admin_principal_generates_edits_and_approves_a_draft_with_primary_and_companion_field_sets()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = DocumentSourceScenario.WithBooking();
        var booking = scenario.Booking = DtoBuilders.BuildBookingDto(
            id: scenario.BookingId,
            tourId: scenario.TourId,
            customerName: "Ada Lovelace",
            companionId: Guid.CreateVersion7(),
            companionName: "Charles Babbage",
            status: BookingStatusDto.Confirmed);
        var soleAdmin = DocumentAuditTestData.CreateContext();

        // Act
        var generated = await scenario.GenerateHandler.Handle(
            new GenerateContractDraftCommand(booking.Id, soleAdmin, DocumentIdempotencyTestData.NewKey()),
            ct);
        var documentId = generated.Value;
        var reviewed = await scenario.BeginReviewHandler.Handle(new BeginDocumentReviewCommand(documentId, soleAdmin), ct);
        var edited = await scenario.UpdateFieldHandler.Handle(
            new UpdateDocumentFieldCommand(documentId, "greeting", "Dear Ada and Charles,", soleAdmin), ct);
        var approved = await scenario.ApproveHandler.Handle(new ApproveDocumentCommand(documentId, soleAdmin), ct);

        // Assert
        AdminAuthorization.PermissionsByRole["Admin"].ShouldContain(AdminAuthorization.DocumentManage);
        generated.IsSuccess.ShouldBeTrue();
        reviewed.IsSuccess.ShouldBeTrue();
        edited.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        var document = scenario.Store.AddedDocuments.ShouldHaveSingleItem();
        document.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var fields = document.ReviewedFields();
        fields.ShouldContain(field => field.Id == "primary-traveler-name" && field.Value == "Ada Lovelace");
        fields.ShouldContain(field => field.Id == "primary-traveler-bike-type");
        fields.ShouldContain(field => field.Id == "companion-traveler-1-name" && field.Value == "Charles Babbage");
        fields.ShouldContain(field => field.Id == "companion-traveler-1-bike-type");
        fields.ShouldHaveSingleItem(field => field.Id == "greeting").RenderedValue.ShouldBe("Dear Ada and Charles,");
        scenario.Store.SaveCount.ShouldBe(4);
    }
}
