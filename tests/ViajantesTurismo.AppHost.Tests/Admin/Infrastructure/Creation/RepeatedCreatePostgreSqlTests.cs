using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Creation;

/// <summary>Proves that the database accepts one create per caller-sent identifier and that every repeat is the already-created conflict.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class RepeatedCreatePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(RepeatedCreateScenario.Tour)]
    [InlineData(RepeatedCreateScenario.Customer)]
    [InlineData(RepeatedCreateScenario.StaffMember)]
    [InlineData(RepeatedCreateScenario.SubjectRequest)]
    [InlineData(RepeatedCreateScenario.DocumentHold)]
    public async Task Of_two_racing_creates_with_one_identifier_one_succeeds_and_every_other_attempt_is_already_created(string record)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await RepeatedCreateScenario.Create(fixture, ct);
        var id = Guid.CreateVersion7();

        // Act
        var raced = await scenario.RaceCreates(record, id, ct);
        var repeated = await scenario.CreateRecord(record, id, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
        repeated.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
    }

    [Fact]
    public async Task A_booking_identifier_already_used_on_another_tour_is_already_created()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await RepeatedCreateScenario.Create(fixture, ct);

        // Act
        var errors = await scenario.BookTwoToursWithOneIdentifier(Guid.CreateVersion7(), ct);

        // Assert
        errors.ShouldBe([null, CreationErrors.AlreadyCreated().ErrorDetails]);
    }
}
