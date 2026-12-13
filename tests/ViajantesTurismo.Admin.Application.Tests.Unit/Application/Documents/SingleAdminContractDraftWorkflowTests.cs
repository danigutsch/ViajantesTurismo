using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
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
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(
            id: tourData.BookingId,
            tourId: tourData.TourId,
            customerName: "Ada Lovelace",
            companionId: Guid.CreateVersion7(),
            companionName: "Charles Babbage",
            status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var sources = new FakeQueryService(booking, tour);
        var store = new FakeDocumentStore();
        var soleAdmin = DocumentAuditTestData.CreateContext();
        var generate = new GenerateContractDraftCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());
        var beginReview = new BeginDocumentReviewCommandHandler(store, TimeProvider.System);
        var updateField = new UpdateDocumentFieldCommandHandler(store, TimeProvider.System);
        var approve = new ApproveDocumentCommandHandler(
            store, TimeProvider.System, new DocumentSourceVersionReader(sources));

        // Act
        var generated = await generate.Handle(
            new GenerateContractDraftCommand(booking.Id, soleAdmin, IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            ct);
        var documentId = generated.Value;
        var reviewed = await beginReview.Handle(new BeginDocumentReviewCommand(documentId, soleAdmin), ct);
        var edited = await updateField.Handle(
            new UpdateDocumentFieldCommand(documentId, "greeting", "Dear Ada and Charles,", soleAdmin), ct);
        var approved = await approve.Handle(new ApproveDocumentCommand(documentId, soleAdmin), ct);

        // Assert
        AdminAuthorization.PermissionsByRole["Admin"].ShouldContain(AdminAuthorization.DocumentManage);
        generated.IsSuccess.ShouldBeTrue();
        reviewed.IsSuccess.ShouldBeTrue();
        edited.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        var document = store.AddedDocuments.ShouldHaveSingleItem();
        document.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var fields = document.ReviewedFields();
        fields.ShouldContain(field => field.Id == "primary-traveler-name" && field.Value == "Ada Lovelace");
        fields.ShouldContain(field => field.Id == "primary-traveler-bike-type");
        fields.ShouldContain(field => field.Id == "companion-traveler-1-name" && field.Value == "Charles Babbage");
        fields.ShouldContain(field => field.Id == "companion-traveler-1-bike-type");
        fields.ShouldHaveSingleItem(field => field.Id == "greeting").RenderedValue.ShouldBe("Dear Ada and Charles,");
        store.SaveCount.ShouldBe(4);
    }
}
