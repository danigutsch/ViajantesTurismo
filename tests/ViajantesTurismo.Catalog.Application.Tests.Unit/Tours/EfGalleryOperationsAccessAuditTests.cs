using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

[TestScope(TestScope.Component)]
public sealed class EfGalleryOperationsAccessAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_recorded_read_keeps_only_its_action_target_actor_outcome_and_time()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = CatalogDbContextTestFactory.Create();
        var audit = new EfGalleryOperationsAccessAudit(database, new FakeTimeProvider(Now));
        var tourId = Guid.CreateVersion7();
        var workflowId = Guid.CreateVersion7();

        // Act
        await audit.Record(new GalleryOperationsAccessRecord(GalleryOperationsAccess.DiagnosticsExported, "operator-1", tourId, 5, workflowId, true), ct);
        var stored = await database.Set<GalleryOperationsAccessAuditEntity>().AsNoTracking().SingleAsync(ct);

        // Assert
        stored.Access.ShouldBe(GalleryOperationsAccess.DiagnosticsExported);
        stored.ActorId.ShouldBe("operator-1");
        stored.CatalogTourId.ShouldBe(tourId);
        stored.Sequence.ShouldBe(5);
        stored.WorkflowCorrelationId.ShouldBe(workflowId);
        stored.Found.ShouldBeTrue();
        stored.OccurredAtUtc.ShouldBe(Now);
        stored.Id.ShouldNotBe(Guid.Empty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(129)]
    public async Task A_blank_or_overlong_actor_is_rejected_before_saving(int length)
    {
        // Arrange
        var actorId = length == 0 ? " " : new string('a', length);
        var ct = TestContext.Current.CancellationToken;
        await using var database = CatalogDbContextTestFactory.Create();
        var audit = new EfGalleryOperationsAccessAudit(database, new FakeTimeProvider(Now));

        // Act
        var record = () => audit.Record(
            new GalleryOperationsAccessRecord(GalleryOperationsAccess.WorkflowTraced, actorId, null, null, Guid.CreateVersion7(), false), ct).AsTask();

        // Assert
        await record.ShouldThrow<ArgumentException>();
        var count = await database.Set<GalleryOperationsAccessAuditEntity>().CountAsync(ct);
        count.ShouldBe(0);
    }
}
