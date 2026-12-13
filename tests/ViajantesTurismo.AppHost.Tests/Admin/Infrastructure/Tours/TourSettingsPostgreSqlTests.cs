using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Tours;

/// <summary>Proves that the company-wide choices for new tours are stored once and that a lost race is reported.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class TourSettingsPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task The_default_currency_is_euro_until_another_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);

        // Act
        var before = await scenario.Session.ReadDefaultTourCurrency(ct);
        await scenario.Prepare(new UpdateTourSettingsCommand("BRL"), ct);
        var first = await scenario.Session.ReadDefaultTourCurrency(ct);
        await scenario.Prepare(new UpdateTourSettingsCommand("USD"), ct);
        var second = await scenario.Session.ReadDefaultTourCurrency(ct);

        // Assert
        before.ShouldBe("EUR");
        first.ShouldBe("BRL");
        second.ShouldBe("USD");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Of_two_changes_at_once_one_is_stored_and_the_other_is_refused(bool alreadyStored)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        if (alreadyStored)
        {
            await scenario.Prepare(new UpdateTourSettingsCommand("EUR"), ct);
        }

        // Act
        var raced = await scenario.Race("\"TourSettings\"", new UpdateTourSettingsCommand("BRL"), new UpdateTourSettingsCommand("USD"), ct);
        var stored = await scenario.Session.ReadDefaultTourCurrency(ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        stored.ShouldBe(raced[0] is null ? "BRL" : "USD");
    }
}
