using SharedKernel.Branding.Projection;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Branding;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class AuthorizeBrandingReseedCommandHandlerTests
{
    [Fact]
    public async Task A_sole_admin_begins_recovery_and_authorizes_the_reseed_the_worker_applies()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await BrandingRecoveryScenario.Applied(4);
        var newEpoch = Guid.CreateVersion7();
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 1, brandName: "Restored", epoch: newEpoch);
        var begin = BrandingRecoveryCommandTestData.Begin();
        var authorize = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 4, reseed.EventId, newEpoch, 1);

        // Act
        var begun = await scenario.BeginHandler.Handle(begin, ct);
        var authorized = await scenario.AuthorizeHandler.Handle(authorize, ct);
        await scenario.Applier.Apply(reseed, ct);

        // Assert
        begun.IsSuccess.ShouldBeTrue();
        authorized.IsSuccess.ShouldBeTrue();
        scenario.Actions.Actions.Select(action => action.Kind).ShouldBe([BrandingRecoveryActionKind.Begin, BrandingRecoveryActionKind.AuthorizeReseed]);
        scenario.Actions.Actions.Select(action => action.ActorId).Distinct().ShouldHaveSingleItem().ShouldBe(BrandingRecoveryCommandTestData.AdminSubject);
        var authorization = scenario.Actions.Actions[1];
        authorization.EventId.ShouldBe(reseed.EventId);
        authorization.TargetEpoch.ShouldBe(newEpoch);
        authorization.TargetRevision.ShouldBe(1);
        authorization.ExpectedEpoch.ShouldBe(BrandingProjectionTestData.Epoch);
        authorization.ExpectedRevision.ShouldBe(4);
        authorization.IncidentReference.ShouldBe("INC-42");
        scenario.Projection.Recovery.ShouldNotBeNull().IsReady.ShouldBeTrue();
        scenario.Projection.Current.ShouldNotBeNull().BrandName.ShouldBe("Restored");
        var completed = scenario.Projection.Audit.ShouldHaveSingleItem();
        completed.Kind.ShouldBe(BrandingRecoveryAuditKind.EpochTransition);
        completed.Actor.ShouldBe(BrandingRecoveryCommandTestData.AdminSubject);
    }

    [Fact]
    public async Task Retrying_both_requests_after_the_reseed_completed_succeeds_without_new_audits()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await BrandingRecoveryScenario.Applied(4);
        var reseed = BrandingProjectionTestData.CreateEvent(revision: 4);
        var begin = BrandingRecoveryCommandTestData.Begin();
        var authorize = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 4, reseed.EventId, BrandingProjectionTestData.Epoch, 4);
        _ = await scenario.BeginHandler.Handle(begin, ct);
        _ = await scenario.AuthorizeHandler.Handle(authorize, ct);
        await scenario.Applier.Apply(reseed, ct);

        // Act
        var beginRetry = await scenario.BeginHandler.Handle(begin, ct);
        var authorizeRetry = await scenario.AuthorizeHandler.Handle(authorize, ct);

        // Assert
        beginRetry.IsSuccess.ShouldBeTrue();
        authorizeRetry.IsSuccess.ShouldBeTrue();
        scenario.Actions.Actions.Count.ShouldBe(2);
        scenario.Projection.Recovery.ShouldNotBeNull().IsReady.ShouldBeTrue();
        scenario.Projection.Audit.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryAuditKind.SameEpochReseed);
    }

    [Fact]
    public async Task Authorizing_without_an_active_recovery_is_a_conflict_and_records_nothing()
    {
        // Arrange
        var scenario = BrandingRecoveryScenario.Empty();
        var command = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), 1);

        // Act
        var result = await scenario.AuthorizeHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Projection.Recovery.ShouldBeNull();
        scenario.Actions.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_stale_expected_watermark_is_a_conflict_and_records_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await BrandingRecoveryScenario.RecoveringFrom(4);
        var command = BrandingRecoveryCommandTestData.Authorize(BrandingProjectionTestData.Epoch, 3, Guid.CreateVersion7(), BrandingProjectionTestData.Epoch, 4);

        // Act
        var result = await scenario.AuthorizeHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Projection.ShouldAwaitAuthorization();
        scenario.Actions.ShouldHoldOnlyTheBegin();
    }

    [Fact]
    public async Task An_empty_reseed_identity_is_invalid_and_records_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await BrandingRecoveryScenario.Recovering();
        var command = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.Empty, Guid.CreateVersion7(), 1);

        // Act
        var result = await scenario.AuthorizeHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Projection.ShouldAwaitAuthorization();
        scenario.Actions.ShouldHoldOnlyTheBegin();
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
        var scenario = await BrandingRecoveryScenario.Recovering();
        var command = BrandingRecoveryCommandTestData.Authorize(
            null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), 1,
            reason: reason, incidentReference: incidentReference, confirmed: confirmed, actorId: actorId);

        // Act
        var result = await scenario.AuthorizeHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Projection.ShouldAwaitAuthorization();
        scenario.Actions.Actions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Reusing_a_request_identifier_for_another_reseed_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await BrandingRecoveryScenario.Recovering();
        var requestId = Guid.CreateVersion7();
        var epoch = Guid.CreateVersion7();
        var first = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), epoch, 1, requestId);
        var other = BrandingRecoveryCommandTestData.Authorize(null, null, Guid.CreateVersion7(), epoch, 1, requestId);
        _ = await scenario.AuthorizeHandler.Handle(first, ct);

        // Act
        var result = await scenario.AuthorizeHandler.Handle(other, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Projection.Recovery.ShouldNotBeNull().Authorization.ShouldNotBeNull().EventId.ShouldBe(first.Input.EventId);
        scenario.Actions.Actions.Count.ShouldBe(2);
    }
}
