using SharedKernel.ContentRights;
using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class EfContentCreditStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_saved_credit_and_its_audit_records_are_read_back_by_a_new_context()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (database, root) = (Guid.CreateVersion7().ToString("N"), new InMemoryDatabaseRoot());
        var credit = ContentCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;
        await using (var writing = CatalogDbContextTestFactory.Create(database, root))
        {
            var store = new EfContentCreditStore(writing);
            await store.Save(credit, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Record, Now), ct);
            var tracked = await store.GetCredit(credit.SubjectId, ct);
            tracked.ShouldNotBeNull().Approve().IsSuccess.ShouldBeTrue();
            await store.Save(tracked, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Approve, Now.AddMinutes(1)), ct);
        }

        await using var reading = CatalogDbContextTestFactory.Create(database, root);
        var readStore = new EfContentCreditStore(reading);

        // Act
        var saved = await readStore.GetCredit(credit.SubjectId, ct);
        var audit = await readStore.ListAudit(credit.SubjectId, ct);

        // Assert
        saved.ShouldNotBeNull();
        saved.Status.ShouldBe(ContentCreditStatus.Approved);
        saved.Fields.ShouldBe(credit.Fields);
        audit.Select(record => record.Operation).ShouldBe([ContentCreditOperation.Record, ContentCreditOperation.Approve]);
    }

    [Fact]
    public async Task Each_stored_change_of_a_credit_gives_it_the_next_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfContentCreditStore(context);
        var credit = ContentCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;
        await store.Save(credit, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Record, Now), ct);
        var recorded = credit.Version;

        // Act
        credit.Approve();
        await store.Save(credit, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Approve, Now.AddMinutes(1)), ct);
        var approved = credit.Version;
        credit.Revise(PhotoCreditTestData.Fields(creatorName: "Bruno Costa"));
        await store.Save(credit, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Record, Now.AddMinutes(2)), ct);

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
        var store = new EfContentCreditStore(context);
        var published = PhotoCreditTestData.InStatus(ContentCreditStatus.Published);
        var approved = PhotoCreditTestData.InStatus(ContentCreditStatus.Approved);
        var unrequested = PhotoCreditTestData.InStatus(ContentCreditStatus.Published);
        foreach (var credit in new[] { published, approved, unrequested })
        {
            await store.Save(credit, PhotoCreditTestData.Audit(credit, ContentCreditOperation.Record, Now), ct);
        }

        // Act
        var listed = await store.ListPublished([published.SubjectId, approved.SubjectId], ct);

        // Assert
        listed.Keys.ShouldHaveSingleItem().ShouldBe(published.SubjectId);
    }

    [Fact]
    public async Task An_image_without_a_credit_has_none_and_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfContentCreditStore(context);
        var imageId = Guid.CreateVersion7();

        // Act
        var credit = await store.GetCredit(imageId, ct);
        var audit = await store.ListAudit(imageId, ct);

        // Assert
        credit.ShouldBeNull();
        audit.ShouldBeEmpty();
    }
}
