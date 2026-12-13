using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class BrandingLostProjectionRecoveryTests
{
    [Fact]
    public async Task A_redelivered_revision_under_a_new_event_identity_is_acknowledged_as_stale_without_a_replacement()
    {
        // Arrange
        var store = new FakeBrandingProjectionStore();
        var applier = new BrandingProjectionApplier(store, TimeProvider.System);
        await applier.Apply(BrandingProjectionTestData.CreateEvent(revision: 2), TestContext.Current.CancellationToken);
        var applied = store.Current.ShouldNotBeNull();
        var duplicate = BrandingProjectionTestData.CreateEvent(revision: 2);

        // Act
        await applier.Apply(duplicate, TestContext.Current.CancellationToken);

        // Assert
        store.Current.ShouldBeSameAs(applied);
        var entry = store.Inbox[^1];
        entry.EventId.ShouldBe(duplicate.EventId);
        entry.Outcome.ShouldBe(BrandingInboxOutcome.Stale);
        entry.ReasonCode.ShouldBeNull();
    }

    [Fact]
    public async Task A_lost_projection_is_reseeded_after_an_authorization_that_expected_no_watermark()
    {
        // Arrange
        var store = new FakeBrandingProjectionStore();
        var service = new BrandingProjectionRecoveryService(store, TimeProvider.System);
        await service.Begin("projection-lost", TestContext.Current.CancellationToken);
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 5, brandName: "Restored");
        var request = new BrandingReseedRequest(null, null, reseed.EventId, reseed.SourceEpoch, reseed.SourceRevision, "restore", "INC-42", "operator@example.test");
        var authorized = await service.AuthorizeReseed(request, TestContext.Current.CancellationToken);

        // Act
        await new BrandingProjectionApplier(store, TimeProvider.System).Apply(reseed, TestContext.Current.CancellationToken);

        // Assert
        authorized.IsSuccess.ShouldBeTrue();
        store.Current.ShouldNotBeNull().BrandName.ShouldBe("Restored");
        store.Recovery.ShouldNotBeNull().IsReady.ShouldBeTrue();
        var audit = store.Audit.ShouldHaveSingleItem();
        audit.Id.ShouldNotBe(Guid.Empty);
        audit.Kind.ShouldBe(BrandingRecoveryAuditKind.EpochTransition);
        audit.OldEpoch.ShouldBeNull();
        audit.OldRevision.ShouldBeNull();
        audit.EventId.ShouldBe(reseed.EventId);
        audit.Reason.ShouldBe("restore");
        audit.IncidentReference.ShouldBe("INC-42");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Authorizing_against_a_lost_projection_refuses_a_request_that_expects_a_watermark(bool expectsEpoch, bool expectsRevision)
    {
        // Arrange
        var store = new FakeBrandingProjectionStore();
        var service = new BrandingProjectionRecoveryService(store, TimeProvider.System);
        await service.Begin("projection-lost", TestContext.Current.CancellationToken);
        var request = BrandingProjectionTestData.CreateReseedRequest(
            expectsEpoch ? BrandingProjectionTestData.Epoch : null, expectsRevision ? 4 : null, BrandingProjectionTestData.Epoch, 5);

        // Act
        var result = await service.AuthorizeReseed(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        store.Recovery.ShouldNotBeNull().Authorization.ShouldBeNull();
    }

    [Fact]
    public void A_ready_projection_cannot_take_a_reseed_authorization()
    {
        // Arrange
        var authorization = BrandingProjectionTestData.CreateAuthorization(BrandingProjectionTestData.CreateEvent(revision: 1));

        // Act
        Action authorize = () => BrandingProjectionRecovery.Ready.Authorize(authorization);

        // Assert
        authorize.ShouldThrow<InvalidOperationException>().Message.ShouldContain("recovering", StringComparison.Ordinal);
    }
}
