using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.UnitTests.ContractRules;

/// <summary>Verifies the wire shape and retry rule of the gallery operations contracts and the media metadata contracts.</summary>
public sealed class CatalogGalleryContractTests
{
    private static readonly DateTimeOffset ObservedAt = new(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Placement_status_keeps_every_optional_detail_across_serialization()
    {
        // Arrange
        var wake = new CatalogGalleryOriginalWakeDeliveryDto(ObservedAt, ObservedAt.AddMinutes(1), 2, ObservedAt.AddMinutes(2), ObservedAt.AddMinutes(3));
        var pending = new CatalogGalleryPendingWakeDeliveryDto(Guid.CreateVersion7(), ObservedAt, 1, null, ObservedAt.AddMinutes(5));
        var status = new GetCatalogGalleryPlacementStatusDto(
            Guid.CreateVersion7(), 4, Guid.CreateVersion7(), CatalogGalleryPlacementStatusDto.ClosedByRetirement, 9, ObservedAt, ObservedAt.AddHours(1))
        {
            TerminalEventId = Guid.CreateVersion7(),
            CausationEventId = Guid.CreateVersion7(),
            TriggeringWakeEventId = Guid.CreateVersion7(),
            Retirement = new CatalogGalleryRetirementDto(Guid.CreateVersion7(), ObservedAt.AddHours(1)),
            OriginalWake = wake,
            TriggeringWake = new CatalogGalleryOriginalWakeDeliveryDto(ObservedAt, null, 0, null, null),
            RelatedPendingWakes = [pending]
        };

        // Act
        var json = JsonSerializer.SerializeToElement(status, JsonSerializerOptions.Web);
        var restored = json.Deserialize<GetCatalogGalleryPlacementStatusDto>(JsonSerializerOptions.Web).ShouldNotBeNull();

        // Assert
        restored.TerminalEventId.ShouldBe(status.TerminalEventId);
        restored.CausationEventId.ShouldBe(status.CausationEventId);
        restored.TriggeringWakeEventId.ShouldBe(status.TriggeringWakeEventId);
        restored.Retirement.ShouldBe(status.Retirement);
        restored.OriginalWake.ShouldBe(wake);
        restored.TriggeringWake.ShouldBe(status.TriggeringWake);
        restored.RelatedPendingWakes.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(pending);
        restored.Status.ShouldBe(CatalogGalleryPlacementStatusDto.ClosedByRetirement);
        json.GetProperty("originalWake").GetProperty("failedAttempts").GetInt32().ShouldBe(2);
    }

    [Fact]
    public void Placement_status_omits_optional_details_it_does_not_have()
    {
        // Arrange
        var status = new GetCatalogGalleryPlacementStatusDto(
            Guid.CreateVersion7(), 1, Guid.CreateVersion7(), CatalogGalleryPlacementStatusDto.Pending, null, ObservedAt, null);

        // Act
        var json = JsonSerializer.SerializeToElement(status, JsonSerializerOptions.Web);

        // Assert
        json.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["catalogTourId", "sequence", "intentId", "status", "revision", "acceptedAt", "terminalAt"]);
    }

    [Theory]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, 2, 0, true)]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, 3, -5, true)]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, 1, 0, false)]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, 2, 1, false)]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, 2, null, false)]
    [InlineData(CatalogGalleryPlacementStatusDto.Applied, 2, 0, false)]
    public void Placement_has_a_repeated_wake_retry_due_only_while_pending_with_two_failures_and_a_due_attempt(
        CatalogGalleryPlacementStatusDto placementStatus, int failedAttempts, int? nextAttemptInMinutes, bool expected)
    {
        // Arrange
        DateTimeOffset? nextAttempt = nextAttemptInMinutes is { } minutes ? ObservedAt.AddMinutes(minutes) : null;
        var status = new GetCatalogGalleryPlacementStatusDto(
            Guid.CreateVersion7(), 1, Guid.CreateVersion7(), placementStatus, null, ObservedAt, null)
        {
            RelatedPendingWakes = [new CatalogGalleryPendingWakeDeliveryDto(Guid.CreateVersion7(), ObservedAt, failedAttempts, null, nextAttempt)]
        };

        // Act
        var isDue = status.HasRepeatedWakeRetryDue(ObservedAt);

        // Assert
        isDue.ShouldBe(expected);
    }

    [Fact]
    public void Pending_placement_without_related_wakes_has_no_retry_due()
    {
        // Arrange
        var status = new GetCatalogGalleryPlacementStatusDto(
            Guid.CreateVersion7(), 1, Guid.CreateVersion7(), CatalogGalleryPlacementStatusDto.Pending, null, ObservedAt, null);

        // Act
        var isDue = status.HasRepeatedWakeRetryDue(ObservedAt);

        // Assert
        isDue.ShouldBeFalse();
    }

    [Fact]
    public void Photo_option_serializes_its_label_and_preview_details()
    {
        // Arrange
        var option = new CatalogGalleryPhotoOptionDto(Guid.CreateVersion7(), "Riders at dawn", 640, "image/webp");

        // Act
        var json = JsonSerializer.SerializeToElement(option, JsonSerializerOptions.Web);

        // Assert
        json.GetProperty("id").GetGuid().ShouldBe(option.Id);
        json.GetProperty("label").GetString().ShouldBe("Riders at dawn");
        json.GetProperty("previewWidth").GetInt32().ShouldBe(640);
        json.GetProperty("previewContentType").GetString().ShouldBe("image/webp");
    }

    [Theory]
    [InlineData(1200, 800, 0)]
    [InlineData(0, 800, 1)]
    [InlineData(1200, 0, 1)]
    public void Media_dimensions_must_be_positive(int width, int height, int expectedErrors)
    {
        // Arrange
        var dimensions = new MediaImageDimensionsDto { Width = width, Height = height };

        // Act
        var errors = CatalogContractValidationTestsHelpers.Validate(dimensions);

        // Assert
        errors.Count.ShouldBe(expectedErrors);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 1)]
    public void Media_tour_link_requires_a_non_negative_display_order(int displayOrder, int expectedErrors)
    {
        // Arrange
        var link = new MediaImageTourLinkDto { CatalogTourId = Guid.CreateVersion7(), DisplayOrder = displayOrder, IsCover = true };

        // Act
        var errors = CatalogContractValidationTestsHelpers.Validate(link);

        // Assert
        errors.Count.ShouldBe(expectedErrors);
        link.IsCover.ShouldBeTrue();
    }

    [Fact]
    public void Supported_language_tags_list_english_before_portuguese()
    {
        // Act
        var tags = PublicContentLanguageTags.All;

        // Assert
        tags.ShouldBe(["en-US", "pt-BR"]);
    }
}
