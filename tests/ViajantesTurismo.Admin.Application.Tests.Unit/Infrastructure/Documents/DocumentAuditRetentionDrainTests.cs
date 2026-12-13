using SharedKernel.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditRetentionDrainTests
{
    [Fact]
    public async Task RunBatch_purges_expired_audit_records_through_the_generated_mediator()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 2);

        // Act
        var removedCount = await fixture.RunBatch(TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(2);
        fixture.AuditStore.PurgeCalledAt.ShouldBe(now.UtcDateTime);
    }
}
