using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractDraftTemplateSelectionTests
{
    [Theory]
    [InlineData("1", false)]
    [InlineData("2", true)]
    public async Task Generation_accepts_only_the_current_approved_template_version(string requestedVersion, bool accepted)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId));
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork),
            DocumentTemplateTestData.BumpedRegistry);
        var command = new GenerateContractDraftCommand(
            tourData.BookingId,
            DocumentTemplates.TourServiceContractId,
            requestedVersion,
            DocumentAuditTestData.CreateContext(),
            IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        if (accepted)
        {
            result.IsSuccess.ShouldBeTrue();
            store.AddedDocuments.ShouldHaveSingleItem().TemplateVersion.ShouldBe("2");
            unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
        }
        else
        {
            result.Status.ShouldBe(ResultStatus.Conflict);
            result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateNotApproved().ErrorDetails?.Detail);
            store.AddedLineages.ShouldBeEmpty();
            unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
            command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        }
    }

    [Fact]
    public async Task The_server_selected_command_uses_the_built_in_current_contract_version()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId));
        var (handler, store, _) = ContractDraftRequiredSourceTestData.CreateHandler(sources, tourData);

        // Act
        var result = await handler.Handle(ContractDraftRequiredSourceTestData.CreateCommand(tourData.BookingId), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = store.AddedDocuments.ShouldHaveSingleItem();
        draft.TemplateId.ShouldBe(DocumentTemplates.TourServiceContract.Id);
        draft.TemplateVersion.ShouldBe(DocumentTemplates.TourServiceContract.Version);
        draft.Audience.ShouldBe(DocumentTemplates.TourServiceContract.Audience);
    }
}
