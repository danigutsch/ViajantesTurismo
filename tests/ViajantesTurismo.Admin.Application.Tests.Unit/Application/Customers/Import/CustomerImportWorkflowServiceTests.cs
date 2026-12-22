using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportWorkflowServiceTests
{
    [Theory]
    [InlineData(1999, 12, 31, 0, 1)]
    [InlineData(2000, 1, 1, 1, 0)]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, "Regression")]
    public async Task Import_captures_one_date_for_summary_and_persistence_across_midnight(int year, int month, int day, int successes, int errors)
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(year, month, day, 23, 59, 59, TimeSpan.Zero))
        {
            AutoAdvance = TimeSpan.FromDays(1)
        };
        var scenario = CustomerImportWorkflowScenario.At(clock);
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "birthday@example.com");
        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);
        // Assert
        result.ShouldHaveCounts(successes, errors);
        var actualValue = result.SuccessRows?.Count ?? 0;
        actualValue.ShouldBe(successes);
        var actualValue1 = result.ErrorRows?.Count ?? 0;
        actualValue1.ShouldBe(errors);
        scenario.Store.AllCustomers.Count.ShouldBe(successes);
        clock.ReadCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(1999, 12, 31, 0, 1)]
    [InlineData(2000, 1, 1, 1, 0)]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, "Regression")]
    public async Task Commit_captures_one_date_for_summary_and_persistence_across_midnight(int year, int month, int day, int successes, int errors)
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(year, month, day, 23, 59, 59, TimeSpan.Zero))
        {
            AutoAdvance = TimeSpan.FromDays(1)
        };
        var scenario = CustomerImportWorkflowScenario.At(clock);
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "commit-birthday@example.com");
        // Act
        var result = await scenario.Service.Commit(csv, new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        // Assert
        result.ShouldHaveCounts(successes, errors);
        var actualValue = result.SuccessRows?.Count ?? 0;
        actualValue.ShouldBe(successes);
        var actualValue1 = result.ErrorRows?.Count ?? 0;
        actualValue1.ShouldBe(errors);
        scenario.Store.AllCustomers.Count.ShouldBe(successes);
        clock.ReadCount.ShouldBe(1);
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, "Regression")]
    public async Task Import_summary_and_persistence_reject_the_same_underage_customer()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(1999, 12, 31, 23, 59, 59, TimeSpan.Zero));
        var scenario = CustomerImportWorkflowScenario.At(clock);
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "boundary@example.com");
        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);
        // Assert
        result.ShouldHaveCounts(0, 1);
        result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem().Field.ShouldBe("BirthDate");
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }

    [Fact]
    public async Task ImportAsync_with_fileanddatabaseduplicates_reports_conflicts_using_configured_normalization_rules()
    {
        // Arrange
        const string firstEmail = "jose.silva@example.com";
        const string nameDuplicateEmail = "jose.silva.2@example.com";
        const string dbDuplicateEmail = "existing@example.com";

        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("José", "Silva", firstEmail),
            CustomerImportWorkflowCsvRows.Build("Jose", "Silva", nameDuplicateEmail),
            CustomerImportWorkflowCsvRows.Build("Maria", "Souza", dbDuplicateEmail));

        var scenario = CustomerImportWorkflowScenario.WithSeededEmail(dbDuplicateEmail);

        // Act
        var result = await scenario.Service.Import(csv, CancellationToken.None);

        // Assert
        result.Conflicts.ShouldNotBeNull();
        result.Conflicts.Count.ShouldBe(2);
        result.Conflicts.ShouldContain(c => c.Email.Equals(nameDuplicateEmail, StringComparison.OrdinalIgnoreCase));
        result.Conflicts.ShouldContain(c => c.Email.Equals(dbDuplicateEmail, StringComparison.OrdinalIgnoreCase));
        result.ShouldHaveCounts(0, 0);
    }

    [Fact]
    public async Task Import_reports_a_concurrent_persistence_email_conflict_without_false_success()
    {
        // Arrange
        const string email = "concurrent@example.com";
        var csv = CustomerImportWorkflowScenario.CsvFor("Maria", "Souza", email);
        var scenario = CustomerImportWorkflowScenario.WithConcurrentInsertOf(email);

        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldReportOnlyAConflictFor(email);
    }

    [Fact]
    public async Task Commit_reports_a_concurrent_persistence_email_conflict_without_false_success()
    {
        // Arrange
        const string email = "concurrent-commit@example.com";
        var csv = CustomerImportWorkflowScenario.CsvFor("Maria", "Souza", email);
        var scenario = CustomerImportWorkflowScenario.WithConcurrentInsertOf(email);

        // Act
        var result = await scenario.Service.Commit(csv, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldReportOnlyAConflictFor(email);
    }

    [Fact]
    public async Task Commit_returns_a_retry_error_when_the_competing_record_disappears()
    {
        // Arrange
        const string email = "transient-conflict@example.com";
        var csv = CustomerImportWorkflowScenario.CsvFor("Maria", "Souza", email);
        var scenario = CustomerImportWorkflowScenario.WithRolledBackEmailConflict();

        // Act
        var result = await scenario.Service.Commit(csv, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldHaveCounts(0, 1);
        result.SuccessRows.ShouldBeNull();
        result.Conflicts.ShouldBeNull();
        var errorRows = result.ErrorRows.ShouldNotBeNull();
        var error = errorRows.ShouldHaveSingleItem();
        error.LineNumber.ShouldBe(2);
        error.Email.ShouldBe(email);
        error.Message.ShouldContain("Retry", StringComparison.Ordinal);
    }
}
