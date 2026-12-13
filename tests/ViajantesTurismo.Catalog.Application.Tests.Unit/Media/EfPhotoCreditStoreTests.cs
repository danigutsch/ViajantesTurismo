using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class EfPhotoCreditStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_saved_credit_and_its_audit_records_are_read_back_by_a_new_context()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (database, root) = (Guid.CreateVersion7().ToString("N"), new InMemoryDatabaseRoot());
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;
        await using (var writing = CatalogDbContextTestFactory.Create(database, root))
        {
            var store = new EfPhotoCreditStore(writing);
            await store.Save(credit, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Record, Now), ct);
            var tracked = await store.GetCredit(credit.ImageId, ct);
            tracked.ShouldNotBeNull().Approve().IsSuccess.ShouldBeTrue();
            await store.Save(tracked, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Approve, Now.AddMinutes(1)), ct);
        }

        await using var reading = CatalogDbContextTestFactory.Create(database, root);
        var readStore = new EfPhotoCreditStore(reading);

        // Act
        var saved = await readStore.GetCredit(credit.ImageId, ct);
        var audit = await readStore.ListAudit(credit.ImageId, ct);

        // Assert
        saved.ShouldNotBeNull();
        saved.Status.ShouldBe(PhotoCreditStatus.Approved);
        saved.Fields.ShouldBe(credit.Fields);
        audit.Select(record => record.Operation).ShouldBe([PhotoCreditOperation.Record, PhotoCreditOperation.Approve]);
    }

    [Fact]
    public async Task Each_stored_change_of_a_credit_gives_it_the_next_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfPhotoCreditStore(context);
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;
        await store.Save(credit, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Record, Now), ct);
        var recorded = credit.Version;

        // Act
        credit.Approve();
        await store.Save(credit, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Approve, Now.AddMinutes(1)), ct);
        var approved = credit.Version;
        credit.Revise(PhotoCreditTestData.Fields(creatorName: "Bruno Costa"));
        await store.Save(credit, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Record, Now.AddMinutes(2)), ct);

        // Assert
        recorded.ShouldBe(1);
        approved.ShouldBe(2);
        credit.Version.ShouldBe(3);
    }

    [Fact]
    public async Task Only_published_credits_of_the_requested_images_are_listed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfPhotoCreditStore(context);
        var published = PhotoCreditTestData.InStatus(PhotoCreditStatus.Published);
        var approved = PhotoCreditTestData.InStatus(PhotoCreditStatus.Approved);
        var unrequested = PhotoCreditTestData.InStatus(PhotoCreditStatus.Published);
        foreach (var credit in new[] { published, approved, unrequested })
        {
            await store.Save(credit, PhotoCreditTestData.Audit(credit, PhotoCreditOperation.Record, Now), ct);
        }

        // Act
        var listed = await store.ListPublished([published.ImageId, approved.ImageId], ct);

        // Assert
        listed.Keys.ShouldHaveSingleItem().ShouldBe(published.ImageId);
    }

    [Fact]
    public async Task An_image_without_a_credit_has_none_and_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfPhotoCreditStore(context);
        var imageId = Guid.CreateVersion7();

        // Act
        var credit = await store.GetCredit(imageId, ct);
        var audit = await store.ListAudit(imageId, ct);

        // Assert
        credit.ShouldBeNull();
        audit.ShouldBeEmpty();
    }
}
