using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Proves that a payment command and a booking command cannot both commit on the same version of the tour.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentTourRacePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_first_payment_schedule_is_not_stored_for_a_booking_that_was_deleted_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentTourRaceScenario.Create(fixture, ct);

        // Act
        var (deletion, schedule) = await scenario.DeleteBeforeFirstScheduleIsWritten(ct);

        // Assert
        deletion.ShouldBeNull();
        schedule.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task A_booking_is_not_deleted_when_its_first_payment_schedule_was_stored_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentTourRaceScenario.Create(fixture, ct);

        // Act
        var (schedule, deletion) = await scenario.WriteFirstScheduleBeforeDeletion(ct);

        // Assert
        schedule.ShouldBeNull();
        deletion.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task A_payment_schedule_is_not_approved_for_a_booking_that_was_cancelled_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentTourRaceScenario.Create(fixture, ct);

        // Act
        var (cancellation, approval) = await scenario.CancelBeforeScheduleApprovalIsWritten(ct);

        // Assert
        cancellation.ShouldBeNull();
        approval.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task Payment_instructions_are_not_stored_for_a_booking_that_was_cancelled_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentTourRaceScenario.Create(fixture, ct);

        // Act
        var (cancellation, generation) = await scenario.CancelBeforeInstructionsAreWritten(ct);

        // Assert
        cancellation.ShouldBeNull();
        generation.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }
}
