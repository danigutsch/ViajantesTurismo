using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Verifies which uploads count as the same upload when an image is submitted again.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class MediaImageUploadFingerprintTests
{
    [Fact]
    public void The_same_file_with_equivalent_tags_is_the_same_upload_and_other_tags_make_a_different_one()
    {
        // Arrange
        byte[] original = [0xFF, 0xD8, 0xFF, 0xE0];
        var untagged = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), Stream.Null, "photo.jpg", "image/jpeg", original.Length, "Cyclists in the mountains",
            [new MediaImageTourLink(Guid.CreateVersion7(), 0, true)]);
        var tagged = untagged with
        {
            Tags = ["mountain", "coast"]
        };
        var retried = tagged with
        {
            MediaImageId = Guid.CreateVersion7(),
            Tags = [" mountain ", "coast", "coast"]
        };
        var retagged = tagged with
        {
            Tags = ["mountain", "desert"]
        };
        var withoutTags = untagged with
        {
            Tags = []
        };

        // Act
        var untaggedFingerprint = MediaImageUploadFingerprint.Create(untagged, "image/jpeg", original);
        var taggedFingerprint = MediaImageUploadFingerprint.Create(tagged, "image/jpeg", original);
        var retriedFingerprint = MediaImageUploadFingerprint.Create(retried, "image/jpeg", original);
        var retaggedFingerprint = MediaImageUploadFingerprint.Create(retagged, "image/jpeg", original);
        var withoutTagsFingerprint = MediaImageUploadFingerprint.Create(withoutTags, "image/jpeg", original);

        // Assert
        retriedFingerprint.ShouldBe(taggedFingerprint);
        retaggedFingerprint.ShouldNotBe(taggedFingerprint);
        taggedFingerprint.ShouldNotBe(untaggedFingerprint);
        withoutTagsFingerprint.ShouldBe(untaggedFingerprint);
    }
}
