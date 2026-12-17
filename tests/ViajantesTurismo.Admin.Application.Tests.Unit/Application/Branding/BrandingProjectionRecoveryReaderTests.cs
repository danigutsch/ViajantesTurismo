using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class BrandingProjectionRecoveryReaderTests
{
    [Fact]
    public async Task A_ready_projection_reports_its_watermark_without_recovery_details()
    {
        // Arrange
        var store = new FakeBrandingProjectionStore();
        await new BrandingProjectionApplier(store, TimeProvider.System)
            .Apply(BrandingProjectionTestData.CreateEvent(revision: 7), TestContext.Current.CancellationToken);
        var reader = new BrandingProjectionRecoveryReader(store);

        // Act
        var status = await reader.Read(TestContext.Current.CancellationToken);

        // Assert
        status.IsRecovering.ShouldBeFalse();
        status.RecoveringSince.ShouldBeNull();
        status.SourceEpoch.ShouldBe(BrandingProjectionTestData.Epoch);
        status.SourceRevision.ShouldBe(7);
        status.AuthorizedReseed.ShouldBeNull();
    }

    [Fact]
    public async Task A_lost_projection_in_recovery_reports_the_pending_reseed_authorization()
    {
        // Arrange
        var since = new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 1, epoch: Guid.CreateVersion7());
        var authorization = BrandingProjectionTestData.CreateAuthorization(reseed);
        var store = new FakeBrandingProjectionStore
        {
            Recovery = BrandingProjectionRecovery.Start("projection lost", since).Authorize(authorization),
        };
        var reader = new BrandingProjectionRecoveryReader(store);

        // Act
        var status = await reader.Read(TestContext.Current.CancellationToken);

        // Assert
        status.IsRecovering.ShouldBeTrue();
        status.RecoveringSince.ShouldBe(since);
        status.SourceEpoch.ShouldBeNull();
        status.SourceRevision.ShouldBeNull();
        var pending = status.AuthorizedReseed.ShouldNotBeNull();
        pending.EventId.ShouldBe(reseed.EventId);
        pending.SourceEpoch.ShouldBe(reseed.SourceEpoch);
        pending.SourceRevision.ShouldBe(1);
        pending.AuthorizedAt.ShouldBe(authorization.AuthorizedAt);
    }
}
