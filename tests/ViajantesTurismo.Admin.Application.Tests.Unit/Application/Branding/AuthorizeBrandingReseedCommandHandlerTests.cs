using SharedKernel.Branding.Projection;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class AuthorizeBrandingReseedCommandHandlerTests
{
    [Fact]
    public async Task A_sole_admin_begins_recovery_and_authorizes_the_reseed_the_worker_applies()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var applier = new BrandingProjectionApplier(projection, new FakeTimeProvider(BrandingRecoveryCommandTestData.Now));
        await applier.Apply(BrandingProjectionTestData.CreateEvent(revision: 4), ct);
        var newEpoch = Guid.CreateVersion7();
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 1, brandName: "Restored", epoch: newEpoch);
        var begin = BrandingRecoveryCommandTestData.Begin();
        var authorize = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 4, reseed.EventId, newEpoch, 1);

        // Act
        var begun = await BrandingRecoveryCommandTestData.BeginHandler(projection, actions).Handle(begin, ct);
        var authorized = await BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions).Handle(authorize, ct);
        await applier.Apply(reseed, ct);

        // Assert
        begun.IsSuccess.ShouldBeTrue();
        authorized.IsSuccess.ShouldBeTrue();
        actions.Actions.Select(action => action.Kind).ShouldBe([BrandingRecoveryActionKind.Begin, BrandingRecoveryActionKind.AuthorizeReseed]);
        actions.Actions.Select(action => action.ActorId).Distinct().ShouldHaveSingleItem().ShouldBe(BrandingRecoveryCommandTestData.AdminSubject);
        var authorization = actions.Actions[1];
        authorization.EventId.ShouldBe(reseed.EventId);
        authorization.TargetEpoch.ShouldBe(newEpoch);
        authorization.TargetRevision.ShouldBe(1);
        authorization.ExpectedEpoch.ShouldBe(BrandingProjectionTestData.Epoch);
        authorization.ExpectedRevision.ShouldBe(4);
        authorization.IncidentReference.ShouldBe("INC-42");
        projection.Recovery.ShouldNotBeNull().IsReady.ShouldBeTrue();
        projection.Current.ShouldNotBeNull().BrandName.ShouldBe("Restored");
        var completed = projection.Audit.ShouldHaveSingleItem();
        completed.Kind.ShouldBe(BrandingRecoveryAuditKind.EpochTransition);
        completed.Actor.ShouldBe(BrandingRecoveryCommandTestData.AdminSubject);
    }

    [Fact]
    public async Task Retrying_both_requests_after_the_reseed_completed_succeeds_without_new_audits()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var applier = new BrandingProjectionApplier(projection, new FakeTimeProvider(BrandingRecoveryCommandTestData.Now));
        await applier.Apply(BrandingProjectionTestData.CreateEvent(revision: 4), ct);
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 4);
        var begin = BrandingRecoveryCommandTestData.Begin();
        var authorize = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 4, reseed.EventId, BrandingProjectionTestData.Epoch, 4);
        var beginHandler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);
        var authorizeHandler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        _ = await beginHandler.Handle(begin, ct);
        _ = await authorizeHandler.Handle(authorize, ct);
        await applier.Apply(reseed, ct);

        // Act
        var beginRetry = await beginHandler.Handle(begin, ct);
        var authorizeRetry = await authorizeHandler.Handle(authorize, ct);

        // Assert
        beginRetry.IsSuccess.ShouldBeTrue();
        authorizeRetry.IsSuccess.ShouldBeTrue();
        actions.Actions.Count.ShouldBe(2);
        projection.Recovery.ShouldNotBeNull().IsReady.ShouldBeTrue();
        projection.Audit.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryAuditKind.SameEpochReseed);
    }

    [Fact]
    public async Task Authorizing_without_an_active_recovery_is_a_conflict_and_records_nothing()
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), 1);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        projection.Recovery.ShouldBeNull();
        actions.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_stale_expected_watermark_is_a_conflict_and_records_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        await new BrandingProjectionApplier(projection, TimeProvider.System).Apply(BrandingProjectionTestData.CreateEvent(revision: 4), ct);
        _ = await BrandingRecoveryCommandTestData.BeginHandler(projection, actions).Handle(BrandingRecoveryCommandTestData.Begin(), ct);
        var handler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 3, Guid.CreateVersion7(), BrandingProjectionTestData.Epoch, 4);

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        projection.Recovery.ShouldNotBeNull().Authorization.ShouldBeNull();
        actions.Actions.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryActionKind.Begin);
    }

    [Fact]
    public async Task An_empty_reseed_identity_is_invalid_and_records_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        _ = await BrandingRecoveryCommandTestData.BeginHandler(projection, actions).Handle(BrandingRecoveryCommandTestData.Begin(), ct);
        var handler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.Empty, Guid.CreateVersion7(), 1);

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        projection.Recovery.ShouldNotBeNull().Authorization.ShouldBeNull();
        actions.Actions.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryActionKind.Begin);
    }

    [Theory]
    [InlineData(false, "Restore", "INC-42", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, " ", "INC-42", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "Restore", null, BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "Restore", "INC\0-42", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "Restore", "INC-42", "")]
    public async Task Invalid_input_returns_a_typed_invalid_result_before_any_state_change(
        bool confirmed, string? reason, string? incidentReference, string actorId)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        _ = await BrandingRecoveryCommandTestData.BeginHandler(projection, actions).Handle(BrandingRecoveryCommandTestData.Begin(), ct);
        var handler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Authorize(
            null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), 1,
            reason: reason, incidentReference: incidentReference, confirmed: confirmed, actorId: actorId);

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        projection.Recovery.ShouldNotBeNull().Authorization.ShouldBeNull();
        actions.Actions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Reusing_a_request_identifier_for_another_reseed_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        _ = await BrandingRecoveryCommandTestData.BeginHandler(projection, actions).Handle(BrandingRecoveryCommandTestData.Begin(), ct);
        var handler = BrandingRecoveryCommandTestData.AuthorizeHandler(projection, actions);
        var requestId = Guid.CreateVersion7();
        var epoch = Guid.CreateVersion7();
        var first = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), epoch, 1, requestId);
        var other = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), epoch, 1, requestId);
        _ = await handler.Handle(first, ct);

        // Act
        var result = await handler.Handle(other, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        projection.Recovery.ShouldNotBeNull().Authorization.ShouldNotBeNull().EventId.ShouldBe(first.Input.EventId);
        actions.Actions.Count.ShouldBe(2);
    }
}
