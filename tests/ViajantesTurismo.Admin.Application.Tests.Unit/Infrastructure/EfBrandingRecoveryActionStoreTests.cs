using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Infrastructure.Branding;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class EfBrandingRecoveryActionStoreTests
{
    [Fact]
    public async Task A_recorded_reseed_authorization_reads_back_with_every_audited_field()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var request = new BrandingReseedRequest(
            Guid.CreateVersion7(), 4, Guid.CreateVersion7(), Guid.CreateVersion7(), 1, "Restore after incident", "INC-42", "admin-subject-1");
        var action = BrandingRecoveryAction.ReseedAuthorized(Guid.CreateVersion7(), request, new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        await new EfBrandingRecoveryActionStore(scope.DbContext).Record(action, ct);
        var next = await scope.LeaseNextDbContext();

        // Act
        var found = await new EfBrandingRecoveryActionStore(next).Find(action.RequestId, ct);
        var missing = await new EfBrandingRecoveryActionStore(next).Find(Guid.CreateVersion7(), ct);

        // Assert
        found.ShouldBe(action);
        missing.ShouldBeNull();
    }

    [Fact]
    public async Task A_recorded_begin_keeps_the_reseed_fields_empty()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var action = BrandingRecoveryAction.Started(
            Guid.CreateVersion7(), "admin-subject-1", "Projection lost", new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        await new EfBrandingRecoveryActionStore(scope.DbContext).Record(action, ct);
        var next = await scope.LeaseNextDbContext();

        // Act
        var found = await new EfBrandingRecoveryActionStore(next).Find(action.RequestId, ct);

        // Assert
        var begin = found.ShouldNotBeNull();
        begin.ShouldBe(action);
        begin.Kind.ShouldBe(BrandingRecoveryActionKind.Begin);
        begin.EventId.ShouldBeNull();
        begin.IncidentReference.ShouldBeNull();
    }
}
