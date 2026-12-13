using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class PhotoCreditAuditRecordTests
{
    [Fact]
    public void An_audit_record_keeps_the_operation_actor_and_time()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        var occurredAt = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

        // Act
        var result = PhotoCreditAuditRecord.Create(imageId, PhotoCreditOperation.Publish, "admin-subject", occurredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = result.Value;
        record.Id.ShouldNotBe(Guid.Empty);
        record.ImageId.ShouldBe(imageId);
        record.Operation.ShouldBe(PhotoCreditOperation.Publish);
        record.ActorId.ShouldBe("admin-subject");
        record.OccurredAt.ShouldBe(occurredAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_audit_record_requires_an_actor(string actorId)
    {
        // Arrange
        var occurredAt = DateTimeOffset.UnixEpoch;

        // Act
        var result = PhotoCreditAuditRecord.Create(Guid.CreateVersion7(), PhotoCreditOperation.Record, actorId, occurredAt);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void An_audit_record_rejects_an_actor_longer_than_the_catalog_limit()
    {
        // Arrange
        var actorId = new string('a', CatalogDomainLimits.MaxPhotoCreditActorIdLength + 1);

        // Act
        var result = PhotoCreditAuditRecord.Create(Guid.CreateVersion7(), PhotoCreditOperation.Record, actorId, DateTimeOffset.UnixEpoch);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void An_audit_record_requires_an_image()
    {
        // Arrange
        var occurredAt = DateTimeOffset.UnixEpoch;

        // Act
        Action action = () => _ = PhotoCreditAuditRecord.Create(Guid.Empty, PhotoCreditOperation.Record, "admin", occurredAt);

        // Assert
        action.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void An_audit_record_requires_a_defined_operation()
    {
        // Arrange
        const PhotoCreditOperation operation = (PhotoCreditOperation)99;

        // Act
        Action action = () => _ = PhotoCreditAuditRecord.Create(Guid.CreateVersion7(), operation, "admin", DateTimeOffset.UnixEpoch);

        // Assert
        action.ShouldThrow<ArgumentOutOfRangeException>();
    }
}
