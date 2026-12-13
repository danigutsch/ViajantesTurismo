using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Tests that the save raises the version of a tour or a customer for a change of any of its parts.</summary>
public sealed class AggregateVersionsTests
{
    [Theory]
    [MemberData(nameof(AggregateVersionScenario.TourChanges), MemberType = typeof(AggregateVersionScenario))]
    public async Task A_change_of_any_part_of_a_tour_raises_only_the_tour_version(string change)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);

        // Act
        await scenario.ChangeTour([change], ct);
        var versions = await scenario.ReadVersions(ct);

        // Assert
        versions.ShouldBe((2, 1));
    }

    [Theory]
    [MemberData(nameof(AggregateVersionScenario.CustomerChanges), MemberType = typeof(AggregateVersionScenario))]
    public async Task A_change_of_any_part_of_a_customer_raises_only_the_customer_version(string change)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);

        // Act
        await scenario.ChangeCustomer(change, ct);
        var versions = await scenario.ReadVersions(ct);

        // Assert
        versions.ShouldBe((1, 2));
    }

    [Fact]
    public async Task A_new_record_has_version_one_and_each_later_save_raises_it_by_one()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);
        var created = await scenario.ReadVersions(ct);

        // Act
        await scenario.ChangeTour(["name", "booking notes", "booking status"], ct);
        var changed = await scenario.ReadVersions(ct);

        // Assert
        created.ShouldBe((1, 1));
        changed.ShouldBe((4, 1));
    }

    [Fact]
    public async Task A_record_that_a_change_depends_on_keeps_its_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);

        // Act
        await scenario.ChangeCustomerWhileTheTourIsRequired(tourChanges: false, ct);
        var versions = await scenario.ReadVersions(ct);

        // Assert
        versions.ShouldBe((1, 2));
    }

    [Fact]
    public async Task A_change_is_refused_when_a_record_it_depends_on_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);

        // Act
        var error = await Record.ExceptionAsync(() => scenario.ChangeCustomerWhileTheTourIsRequired(tourChanges: true, ct));

        // Assert
        error.ShouldBeOfType<ConcurrencyConflictException>();
    }

    [Fact]
    public async Task A_part_cannot_be_saved_without_its_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AggregateVersionScenario.Create(ct);

        // Act
        var error = await Record.ExceptionAsync(() => scenario.AddHistoryWithoutItsTour(ct));
        var versions = await scenario.ReadVersions(ct);

        // Assert
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldContain("needs its Booking", StringComparison.Ordinal);
        versions.ShouldBe((1, 1));
    }

    [Fact]
    public void Only_the_known_records_reference_a_versioned_record()
    {
        // Arrange
        // A payment instruction is stored once and never changes; every other record here is a part that raises the version.
        string[] known =
        [
            "Booking of Tour", "DocumentArtifactBody of DocumentDraft", "DocumentDraft of DocumentLineage", "PaymentHistoryRow of Booking",
            "PaymentInstructionRow of Booking", "PaymentInstructionRow of DocumentDraft", "PaymentInstructionRow of PaymentAccountRow"
        ];

        // Act
        var references = AggregateVersionScenario.ReadRecordsThatReferenceAnAggregate();

        // Assert
        references.ShouldBe(known);
    }
}
