using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure;

/// <summary>Covers which failed saves the Admin pipeline answers as a repeated create.</summary>
public sealed class AlreadyCreatedBehaviorTests
{
    private static readonly DeleteTourCommand Command = new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-1", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task A_stored_caller_sent_identifier_is_the_already_created_conflict()
    {
        // Arrange
        var sut = new AlreadyCreatedBehavior<DeleteTourCommand, Result>();

        // Act
        var result = await sut.Handle(
            Command, () => throw new UniqueConstraintViolationException("admin.caller-sent-id", null), TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
    }

    [Fact]
    public async Task Another_unique_rule_keeps_failing()
    {
        // Arrange
        var sut = new AlreadyCreatedBehavior<DeleteTourCommand, Result>();

        // Act
        var exception = await ShouldAssertionExtensions.ShouldThrow<UniqueConstraintViolationException>(async () => await sut.Handle(
            Command, () => throw new UniqueConstraintViolationException("admin.other-rule", null), TestContext.Current.CancellationToken));

        // Assert
        exception.Rule.ShouldBe("admin.other-rule");
    }

    [Fact]
    public async Task A_completed_command_keeps_its_result()
    {
        // Arrange
        var sut = new AlreadyCreatedBehavior<DeleteTourCommand, Result>();

        // Act
        var result = await sut.Handle(Command, () => ValueTask.FromResult(Result.Ok()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }
}
