using SharedKernel.Branding.Projection;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentReadModelMappingTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_hold_reads_without_a_pending_release_when_the_request_is_decided_or_belongs_to_another_hold(bool decided, bool otherHold)
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var hold = (await harness.Place.Handle(harness.CreatePlaceCommand(), TestContext.Current.CancellationToken)).Value;
        string[] staff = decided ? [DocumentHoldHarness.ActorId] : [DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId];
        var request = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), otherHold ? Guid.CreateVersion7() : hold.Id, harness.LineageId, DocumentHoldHarness.ActorId, "reason.case-closed", harness.Now, ActiveStaff.Of(staff)).Value;

        // Act
        var dto = DocumentHoldMapper.MapToGetDocumentHoldDto(hold, harness.Now, request);

        // Assert
        request.IsPending.ShouldBe(!decided);
        dto.Id.ShouldBe(hold.Id);
        dto.PendingRelease.ShouldBeNull();
        dto.IsRestraining.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_received_file_without_its_watermark_or_its_entry_list_has_no_export_content(bool withoutWatermark)
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(BackupPoint.AddHours(3));
        scenario.Source.Add(DocumentDispositionTestData.Removal(Guid.CreateVersion7(), BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var complete = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var partial = withoutWatermark
            ? complete with
            {
                Watermark = null!
            }
            : complete with
            {
                Entries = null!
            };

        // Act
        var mapped = DocumentDispositionHistoryExportMapper.MapToExport(partial);

        // Assert
        DocumentDispositionHistoryExportMapper.MapToExport(complete).ShouldNotBeNull();
        mapped.ShouldBeNull();
    }

    [Fact]
    public async Task A_received_file_with_a_missing_entry_among_present_ones_has_no_export_content()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(BackupPoint.AddHours(3));
        scenario.Source.Add(DocumentDispositionTestData.Removal(Guid.CreateVersion7(), BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var complete = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var partial = complete with
        {
            Entries = [.. complete.Entries, null!]
        };

        // Act
        var mapped = DocumentDispositionHistoryExportMapper.MapToExport(partial);

        // Assert
        complete.Entries.ShouldNotBeEmpty();
        mapped.ShouldBeNull();
    }

    [Fact]
    public async Task A_received_file_that_lists_no_entries_still_has_export_content()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(BackupPoint.AddHours(3));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var complete = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var empty = complete with
        {
            Entries = []
        };

        // Act
        var mapped = DocumentDispositionHistoryExportMapper.MapToExport(empty);

        // Assert
        mapped.ShouldNotBeNull().Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_replay_reports_how_many_entries_lie_beyond_the_watermark()
    {
        // Arrange
        var lineageId = Guid.CreateVersion7();
        var covered = DocumentDispositionTestData.Removal(lineageId, BackupPoint.AddMinutes(1));
        var beyond = DocumentDispositionTestData.Removal(lineageId, BackupPoint.AddHours(2));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(
            new FakeDocumentDispositionHistoryStore(), new RecordingDocumentReplayTarget(), new FakeUnitOfWork());
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, covered, beyond));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Applied.ShouldBe(1);
        result.Value.BeyondWatermark.ShouldBe(1);
    }

    [Fact]
    public void Audit_metadata_of_a_tour_document_names_the_tour_and_revision_and_no_booking()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();

        // Act
        var metadata = new DocumentAuditMetadata(null, 3)
        {
            TourId = tourId
        };

        // Assert
        metadata.BookingId.ShouldBeNull();
        metadata.Revision.ShouldBe(3);
        metadata.TourId.ShouldBe(tourId);
    }

    [Fact]
    public void A_branding_logo_that_is_not_a_raster_image_is_left_out_of_the_snapshot_and_of_its_version()
    {
        // Arrange
        var withoutLogo = DocumentBrandingTestData.ProjectionMatching(DocumentBrandingTestData.CreateSettings(), 1);
        var withVectorLogo = withoutLogo with
        {
            Logo = new BrandingProjectionLogo(new string('a', 64), "image/svg+xml", "<svg/>"u8.ToArray())
        };

        // Act
        var snapshot = DocumentBrandingSnapshotFactory.FromProjection(withVectorLogo);

        // Assert
        snapshot.Snapshot.LogoUri.ShouldBeNull();
        snapshot.Snapshot.Version.ShouldBe(DocumentBrandingSnapshotFactory.FromProjection(withoutLogo).Snapshot.Version);
    }
}
