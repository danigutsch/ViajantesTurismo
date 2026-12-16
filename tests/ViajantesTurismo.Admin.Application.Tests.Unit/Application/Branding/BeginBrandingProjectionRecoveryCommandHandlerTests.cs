using SharedKernel.Branding.Projection;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class BeginBrandingProjectionRecoveryCommandHandlerTests
{
    [Fact]
    public async Task The_sole_admin_raises_the_fence_and_the_audit_records_only_the_subject()
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Begin(reason: "  Projection lost after restore  ");

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var recovery = projection.Recovery.ShouldNotBeNull();
        recovery.Status.ShouldBe(BrandingProjectionStatus.Recovering);
        recovery.Reason.ShouldBe("Projection lost after restore");
        var action = actions.Actions.ShouldHaveSingleItem();
        action.RequestId.ShouldBe(command.Input.RequestId);
        action.Kind.ShouldBe(BrandingRecoveryActionKind.Begin);
        action.ActorId.ShouldBe(BrandingRecoveryCommandTestData.AdminSubject);
        action.Reason.ShouldBe("Projection lost after restore");
        action.OccurredAt.ShouldBe(BrandingRecoveryCommandTestData.Now);
        action.ToString().ShouldNotContain("Projection lost", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retrying_the_same_request_succeeds_without_a_second_audit()
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);
        var command = BrandingRecoveryCommandTestData.Begin();

        // Act
        var first = await handler.Handle(command, TestContext.Current.CancellationToken);
        var retry = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retry.IsSuccess.ShouldBeTrue();
        actions.Actions.ShouldHaveSingleItem();
        projection.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Reusing_a_request_identifier_for_another_reason_is_a_conflict()
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);
        var requestId = Guid.CreateVersion7();
        _ = await handler.Handle(BrandingRecoveryCommandTestData.Begin(requestId, "First reason"), TestContext.Current.CancellationToken);

        // Act
        var result = await handler.Handle(BrandingRecoveryCommandTestData.Begin(requestId, "Second reason"), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        projection.Recovery.ShouldNotBeNull().Reason.ShouldBe("First reason");
        actions.Actions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Beginning_while_recovery_is_in_progress_keeps_the_fence_and_records_nothing()
    {
        // Arrange
        var since = BrandingRecoveryCommandTestData.Now.AddHours(-1);
        var projection = new FakeBrandingProjectionStore { Recovery = BrandingProjectionRecovery.Start("epoch-mismatch", since) };
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);

        // Act
        var result = await handler.Handle(BrandingRecoveryCommandTestData.Begin(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var recovery = projection.Recovery.ShouldNotBeNull();
        recovery.Reason.ShouldBe("epoch-mismatch");
        recovery.Since.ShouldBe(since);
        actions.Actions.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, "Restore", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, null, BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "   ", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "Restore\0", BrandingRecoveryCommandTestData.AdminSubject)]
    [InlineData(true, "Restore", " ")]
    public async Task Invalid_input_returns_a_typed_invalid_result_and_changes_nothing(bool confirmed, string? reason, string actorId)
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);

        // Act
        var result = await handler.Handle(
            BrandingRecoveryCommandTestData.Begin(reason: reason, confirmed: confirmed, actorId: actorId),
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        projection.Recovery.ShouldBeNull();
        actions.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Oversized_text_and_an_empty_request_identifier_are_invalid()
    {
        // Arrange
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var handler = BrandingRecoveryCommandTestData.BeginHandler(projection, actions);
        var longReason = new string('r', BrandingRecoveryLimits.MaxTextLength + 1);
        var longActor = new string('a', BrandingRecoveryLimits.MaxActorIdLength + 1);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var reasonResult = await handler.Handle(BrandingRecoveryCommandTestData.Begin(reason: longReason), ct);
        var actorResult = await handler.Handle(BrandingRecoveryCommandTestData.Begin(actorId: longActor), ct);
        var requestResult = await handler.Handle(BrandingRecoveryCommandTestData.Begin(requestId: Guid.Empty), ct);

        // Assert
        reasonResult.Status.ShouldBe(ResultStatus.Invalid);
        actorResult.Status.ShouldBe(ResultStatus.Invalid);
        requestResult.Status.ShouldBe(ResultStatus.Invalid);
        projection.Recovery.ShouldBeNull();
        actions.Actions.ShouldBeEmpty();
    }
}
