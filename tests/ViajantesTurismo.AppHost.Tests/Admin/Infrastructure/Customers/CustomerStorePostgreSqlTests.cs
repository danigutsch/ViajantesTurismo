using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Customers;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CustomerStorePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
{
    private CustomerEmailPostgreSqlScenario? scenario;

    private CustomerEmailPostgreSqlScenario Scenario =>
        scenario ?? throw new InvalidOperationException("Test scenario is not initialized.");

    public async ValueTask InitializeAsync()
    {
        scenario = await CustomerEmailPostgreSqlScenario.Create(fixture, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (scenario is not null)
        {
            await scenario.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_email_matches_no_customer(string email)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.ApplyLatestMigration(ct);
        var existing = await Scenario.AddCustomer("traveler@example.com", ct);

        // Act
        var found = await Scenario.GetByEmail(email, ct);
        var takenByAnother = await Scenario.EmailExistsExcluding(email, Guid.CreateVersion7(), ct);

        // Assert
        found.ShouldBeNull();
        takenByAnother.ShouldBeFalse();
        var stored = await Scenario.GetByEmail("traveler@example.com", ct);
        stored.ShouldNotBeNull().Id.ShouldBe(existing.Id);
    }

    [Fact]
    public async Task An_email_is_taken_only_when_a_customer_other_than_the_excluded_one_has_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.ApplyLatestMigration(ct);
        var owner = await Scenario.AddCustomer("Owner@Example.com", ct);
        var other = await Scenario.AddCustomer("other@example.com", ct);

        // Act
        var whileEditingOwner = await Scenario.EmailExistsExcluding("owner@example.com", owner.Id, ct);
        var whileEditingOther = await Scenario.EmailExistsExcluding("owner@example.com", other.Id, ct);
        var unusedEmail = await Scenario.EmailExistsExcluding("unused@example.com", other.Id, ct);

        // Assert
        whileEditingOwner.ShouldBeFalse();
        whileEditingOther.ShouldBeTrue();
        unusedEmail.ShouldBeFalse();
    }

    [Fact]
    public async Task A_deleted_customer_is_no_longer_stored_and_frees_its_email()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.ApplyLatestMigration(ct);
        var removed = await Scenario.AddCustomer("removed@example.com", ct);
        var kept = await Scenario.AddCustomer("kept@example.com", ct);

        // Act
        await Scenario.DeleteCustomer(removed.Id, ct);

        // Assert
        var count = await Scenario.CountCustomers(ct);
        count.ShouldBe(1);
        var lookup = await Scenario.GetByEmail("removed@example.com", ct);
        lookup.ShouldBeNull();
        var stillTaken = await Scenario.EmailExistsExcluding("removed@example.com", kept.Id, ct);
        stillTaken.ShouldBeFalse();
    }
}
