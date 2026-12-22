using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentInstructionReadPostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    [Fact]
    public async Task Retained_revision_reads_preserve_masking_and_reviews_without_loading_the_write_aggregate()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion: false);
        var otherBookingId = draft.AddUnscheduledBooking();
        var probe = new DocumentContentQueryProbe();
        Guid firstId;
        Guid lastId;
        await using (var writer = scenario.Open())
        {
            await draft.Seed(writer, ct);
            firstId = await draft.Generate(writer, ct);
            lastId = await draft.Regenerate(writer, firstId, ct);
        }

        // Act
        await using var reader = scenario.Open(probe);
        var retained = await reader.Instructions.ListPageForBooking(draft.BookingId, page: 1, pageSize: 10, ct);
        var contentReadsOfOnePage = probe.Reads;
        var newest = await reader.Instructions.ListPageForBooking(draft.BookingId, page: null, pageSize: 1, ct);
        var oldest = await reader.Instructions.ListPageForBooking(draft.BookingId, page: 99, pageSize: 1, ct);
        var other = await reader.Instructions.ListPageForBooking(otherBookingId, page: 1, pageSize: 1, ct);

        // Assert
        retained.Items.Select(item => item.Document.Id).ShouldBe([lastId, firstId]);
        contentReadsOfOnePage.ShouldBe(1);
        retained.Items[1].Reviews.ShouldHaveSingleItem().ReviewerId.ShouldBe("reviewer");
        retained.Items[0].Reviews.ShouldBeEmpty();
        retained.Items[1].MaskedRecipient.ShouldBe("…3000");
        var newestRevision = newest.Items.ShouldHaveSingleItem();
        newestRevision.Document.Id.ShouldBe(lastId);
        newestRevision.Reviews.ShouldBeEmpty();
        newest.Page.ShouldBe(1);
        newest.Total.ShouldBe(2);
        var oldestRevision = oldest.Items.ShouldHaveSingleItem();
        oldestRevision.Document.Id.ShouldBe(firstId);
        oldestRevision.DocumentVersion.ShouldBe(newestRevision.DocumentVersion);
        oldestRevision.Reviews.ShouldHaveSingleItem().ReviewerId.ShouldBe("reviewer");
        oldestRevision.MaskedRecipient.ShouldBe("…3000");
        oldest.Page.ShouldBe(2);
        oldest.Total.ShouldBe(2);
        other.Items.ShouldBeEmpty();
        other.Total.ShouldBe(0);
        reader.TrackedInstructionRevisions.ShouldBe(0);
    }
}
