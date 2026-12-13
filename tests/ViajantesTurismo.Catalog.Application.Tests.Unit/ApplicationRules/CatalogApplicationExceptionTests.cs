using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Verifies that Catalog application exceptions keep the message and cause they are given.</summary>
public sealed class CatalogApplicationExceptionTests
{
    [Fact]
    public void Gallery_placement_conflict_keeps_its_message_and_cause()
    {
        // Arrange
        var cause = new InvalidOperationException("cause");

        // Act
        var plain = new MediaGalleryPlacementConflictException("The gallery moved.");
        var wrapped = new MediaGalleryPlacementConflictException("The gallery moved.", cause);

        // Assert
        plain.Message.ShouldBe("The gallery moved.");
        plain.InnerException.ShouldBeNull();
        wrapped.Message.ShouldBe("The gallery moved.");
        wrapped.InnerException.ShouldBeSameAs(cause);
    }

    [Fact]
    public void Changed_image_keeps_its_message_and_cause()
    {
        // Arrange
        var cause = new InvalidOperationException("cause");

        // Act
        var plain = new MediaImageChangedException("The image changed.");
        var wrapped = new MediaImageChangedException("The image changed.", cause);

        // Assert
        plain.Message.ShouldBe("The image changed.");
        plain.InnerException.ShouldBeNull();
        wrapped.Message.ShouldBe("The image changed.");
        wrapped.InnerException.ShouldBeSameAs(cause);
    }

    [Fact]
    public void Slug_conflict_keeps_its_message_and_cause()
    {
        // Arrange
        var cause = new InvalidOperationException("cause");

        // Act
        var plain = new CatalogTourSlugConflictException("The slug is taken.");
        var wrapped = new CatalogTourSlugConflictException("The slug is taken.", cause);

        // Assert
        plain.Message.ShouldBe("The slug is taken.");
        plain.InnerException.ShouldBeNull();
        wrapped.Message.ShouldBe("The slug is taken.");
        wrapped.InnerException.ShouldBeSameAs(cause);
    }

    [Fact]
    public void Pending_projection_keeps_its_message()
    {
        // Act
        var pending = new CatalogTourProjectionPendingException("Still projecting.");

        // Assert
        pending.Message.ShouldBe("Still projecting.");
        pending.InnerException.ShouldBeNull();
    }
}
