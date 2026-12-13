using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Proves that of two payment commands that read the same state only one commits, and that the other reports a conflict.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentRacePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task One_operation_key_sent_twice_at_once_creates_one_account_and_gives_both_callers_its_identifier()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var (answers, accounts, audits) = await scenario.CreateAccountTwice(ct);

        // Assert
        answers[0].IsSuccess.ShouldBeTrue();
        answers[1].IsSuccess.ShouldBeTrue();
        answers[0].Value.ShouldBe(answers[1].Value);
        accounts.ShouldBe(1);
        audits.ShouldBe(1);
    }

    [Fact]
    public async Task Of_a_review_and_a_retirement_of_one_account_only_the_first_to_commit_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var (errors, stored) = await scenario.ReviewAndRetireAccount(ct);
        var reviewStored = stored.ReviewedBy is not null;

        // Assert
        errors.Where(error => error is null).ShouldHaveSingleItem();
        errors.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        stored.Version.ShouldBe(2);
        reviewStored.ShouldBe(errors[0] is null);
    }

    [Fact]
    public async Task Of_two_first_payment_schedules_for_one_booking_only_one_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var (errors, version) = await scenario.DraftTwoFirstSchedules(ct);

        // Assert
        errors.Where(error => error is null).ShouldHaveSingleItem();
        errors.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        version.ShouldBe(1);
    }

    [Fact]
    public async Task Of_two_first_instructions_for_one_booking_only_one_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var errors = await scenario.GenerateTwice(ct);

        // Assert
        errors.Where(error => error is null).ShouldHaveSingleItem();
        errors.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task Instructions_are_not_approved_on_a_review_that_requested_changes_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var errors = await scenario.RequestChangesAndApprove(ct);

        // Assert
        errors.Where(error => error is null).ShouldHaveSingleItem();
        errors.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task Instructions_are_not_generated_for_an_account_that_was_retired_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var (retirement, generation) = await scenario.RetireBeforeInstructionsAreWritten(ct);

        // Assert
        retirement.ShouldBeNull();
        generation.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }

    [Fact]
    public async Task Instructions_are_not_finalized_for_an_account_that_was_retired_meanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PaymentRaceScenario.Create(fixture, ct);

        // Act
        var (retirement, finalization) = await scenario.RetireBeforeFinalizationIsWritten(ct);

        // Assert
        retirement.ShouldBeNull();
        finalization.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }
}
