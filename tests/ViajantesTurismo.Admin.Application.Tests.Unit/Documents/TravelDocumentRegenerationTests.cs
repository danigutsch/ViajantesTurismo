using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Protects what a regenerated revision takes from its own generation and from the revision it replaces.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentRegenerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_regenerated_revision_records_the_branding_and_travelers_of_its_own_generation()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Latest();
        var companion = Guid.CreateVersion7();
        var draft = TravelDocumentBuilder.Draft(document.Lineage.SourceId) with
        {
            BrandingSourceRevision = 7,
            TravelerCustomerIds = [TravelDocumentBuilder.TravelerCustomerId, companion],
        };

        // Act
        var second = document.Regenerate(first.Id, draft, Now, DocumentAuditTestData.CreateContext()).Value;

        // Assert
        (second.Number, second.ReplacesRevisionId, second.CreatedAt).ShouldBe((2, first.Id, Now));
        var facts = document.GetFacts(second.Id).ShouldNotBeNull();
        facts.BrandingSourceRevision.ShouldBe(7);
        facts.TravelerCustomerIds.ShouldBe([TravelDocumentBuilder.TravelerCustomerId, companion]);
        document.GetFacts(first.Id).ShouldNotBeNull().TravelerCustomerIds.ShouldBe([TravelDocumentBuilder.TravelerCustomerId]);
        document.Lineage.PendingAuditEntries.ShouldHaveSingleItem().Operation.ShouldBe(DocumentLifecycleOperation.Regenerate);
    }

    [Fact]
    public void A_revision_that_a_purge_removed_while_the_document_was_read_cannot_be_regenerated()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var read = DocumentLineage.Restore(document.Lineage.Snapshot()).Value;
        var content = TravelDocumentBuilder.Draft(document.Lineage.SourceId);
        var removed = read.Regenerate(
            document.Latest().Id, content.Origin, content.Content, TimeSpan.FromDays(1), TravelDocumentBuilder.AuditContext().At(Now)).Value;
        document.Attach(read, version: 1);

        // Act
        var regenerated = document.Regenerate(removed.Id, content, Now, DocumentAuditTestData.CreateContext());

        // Assert
        regenerated.Status.ShouldBe(ResultStatus.NotFound);
        read.Revisions.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("Dear customer", "Dear Ada")]
    [InlineData("Dear guest", "Dear guest")]
    public void A_staff_value_is_kept_only_while_the_generated_value_is_unchanged(string regeneratedGreeting, string expected)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Latest();
        document.EditField(first.Id, "greeting", "Dear Ada", Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        var content = TravelDocumentBuilder.Content(
            [TravelDocumentBuilder.Reference("ABC123"), TravelDocumentBuilder.Greeting(regeneratedGreeting)]);

        // Act
        var second = document.Regenerated(first.Id, Now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, content: content));

        // Assert
        second.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe(expected);
        first.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Dear Ada");
    }

    [Fact]
    public void A_refused_regeneration_adds_no_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Latest();
        var second = document.Regenerated(first.Id, Now);
        var context = DocumentAuditTestData.CreateContext();
        var draft = TravelDocumentBuilder.Draft(document.Lineage.SourceId);

        // Act
        var replacedBefore = document.Regenerate(first.Id, draft, Now, context);
        var unknownRevision = document.Regenerate(Guid.CreateVersion7(), draft, Now, context);
        var withoutTraveler = document.Regenerate(second.Id, draft with
        {
            TravelerCustomerIds = []
        }, Now, context);
        var otherSource = document.Regenerate(second.Id, TravelDocumentBuilder.Draft(Guid.CreateVersion7()), Now, context);

        // Assert
        replacedBefore.Status.ShouldBe(ResultStatus.Conflict);
        unknownRevision.Status.ShouldBe(ResultStatus.NotFound);
        withoutTraveler.ShouldBeInvalid("travelerCustomerIds");
        otherSource.IsFailure.ShouldBeTrue();
        document.Revisions.Count.ShouldBe(2);
        document.Lineage.Revisions.Count.ShouldBe(2);
    }

    [Fact]
    public void A_regenerated_tour_document_keeps_its_tour()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var draft = TravelDocumentBuilder.Draft(tourId) with
        {
            TravelerCustomerIds = []
        };
        var document = TravelDocument.Create(
            Guid.CreateVersion7(), DocumentType.TourPresentation, DocumentAudience.Prospect, draft, Now, DocumentAuditTestData.CreateContext()).Value;

        // Act
        var second = document.Regenerated(document.Latest().Id, Now, draft);

        // Assert
        (document.TourId, document.BookingId).ShouldBe((tourId, null));
        second.Origin.SourceId.ShouldBe(tourId);
        document.GetFacts(second.Id).ShouldNotBeNull().TravelerCustomerIds.ShouldBeEmpty();
    }
}
