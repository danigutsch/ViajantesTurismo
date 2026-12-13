namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Tests which rows belong to which versioned record of the Admin model.</summary>
public sealed class RecordVersionTests
{
    [Theory]
    [MemberData(nameof(RecordVersionScenario.Changes), MemberType = typeof(RecordVersionScenario))]
    public async Task A_change_raises_the_version_of_its_records_and_of_no_other(string records, string change)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(records);
        var ct = TestContext.Current.CancellationToken;
        var scenario = await RecordVersionScenario.Create(ct);
        var before = await scenario.ReadVersions(ct);

        // Act
        await scenario.Apply(records, change, ct);
        var after = await scenario.ReadVersions(ct);

        // Assert
        before.Values.ShouldAllSatisfy(static version => version.ShouldBe(1));
        after.Where(static version => version.Value != 1).ShouldBe(records.Split(", ").Select(static record => new KeyValuePair<string, long>(record, 2)));
    }

    [Fact]
    public async Task A_download_of_a_payment_instruction_raises_no_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await RecordVersionScenario.Create(ct);

        // Act
        await scenario.RecordDownload(ct);
        var versions = await scenario.ReadVersions(ct);

        // Assert
        versions.Values.ShouldAllSatisfy(static version => version.ShouldBe(1));
    }

    [Fact]
    public void Every_foreign_key_of_the_model_is_known()
    {
        // Arrange
        // The save raises the version of the referenced record for each of them, except for the booking and the account of a payment
        // instruction, and for the booking of a payment history, whose store marks it as changed. Decide the same for a new foreign key, and add a change of its record to the scenario.
        string[] known =
        [
            "Booking of Tour", "DocumentArtifactBody of DocumentDraft", "DocumentDraft of DocumentLineage", "PaymentHistoryRow of Booking",
            "PaymentInstructionRow of Booking", "PaymentInstructionRow of DocumentDraft", "PaymentInstructionRow of PaymentAccountRow",
            "StaffMember of StaffDirectory"
        ];

        // Act
        var foreignKeys = RecordVersionScenario.ReadForeignKeys();

        // Assert
        foreignKeys.ShouldBe(known);
    }
}
