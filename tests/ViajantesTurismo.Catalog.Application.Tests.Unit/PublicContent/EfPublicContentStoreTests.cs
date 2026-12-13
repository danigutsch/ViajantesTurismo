using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;

public sealed class EfPublicContentStoreTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Invalid_lookup_keys_still_honor_cancellation(string key)
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        Func<Task> read = () => store.GetContent(key, cancellation.Token);

        // Assert
        await read.ShouldThrow<OperationCanceledException>();
    }

    [Theory]
    [InlineData("Home.Hero", "HOME.HERO")]
    [InlineData("home.i\u0307", "HOME.I\u0307")]
    public async Task Store_materializes_the_same_canonical_identity_after_tracking_is_cleared(string input, string expected)
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var content = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, key: input);
        await store.AddContent(content, TestContext.Current.CancellationToken);
        dbContext.ChangeTracker.Clear();

        // Act
        var loaded = await store.GetContent(content.ContentKey, TestContext.Current.CancellationToken);

        // Assert
        loaded.ShouldNotBeNull();
        loaded.ContentKey.ShouldBe(content.ContentKey);
        loaded.Key.ShouldBe(expected);
        loaded.Id.ShouldBe(content.Id);
    }

    [Fact]
    public async Task Store_persists_and_loads_content_by_sanitized_key()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var content = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: true);

        // Act
        await store.AddContent(content, TestContext.Current.CancellationToken);
        var saved = await store.GetContent($"  {content.Key}  ", TestContext.Current.CancellationToken);

        // Assert
        _ = saved.ShouldNotBeNull();
        saved.Key.ShouldBe(content.Key);
        saved.SourceLanguage.ShouldBe(content.SourceLanguage);
        saved.Variants.OrderBy(variant => variant.Language.Value, StringComparer.Ordinal).ShouldBe(content.Variants.OrderBy(variant => variant.Language.Value, StringComparer.Ordinal));
        saved.PublicationState.ShouldBe(content.PublicationState);
    }

    [Fact]
    public async Task Store_replaces_existing_content_with_the_same_key()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var original = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: true);
        var replacement = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, id: original.Id);

        // Act
        await store.AddContent(original, TestContext.Current.CancellationToken);
        var replaced = original.ReplaceWith(replacement);
        var updated = await store.UpdateContent(original, TestContext.Current.CancellationToken);
        dbContext.ChangeTracker.Clear();
        var saved = await store.GetContent(replacement.Key, TestContext.Current.CancellationToken);

        // Assert
        replaced.IsSuccess.ShouldBeTrue();
        updated.IsSuccess.ShouldBeTrue();
        _ = saved.ShouldNotBeNull();
        saved.Id.ShouldBe(original.Id);
        saved.Version.ShouldBe(2);
        saved.PublicationState.ShouldBe(replacement.PublicationState);
    }

    [Fact]
    public async Task Store_refuses_an_identifier_that_is_stored_under_another_key()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var original = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: true);
        await store.AddContent(original, ct);
        var other = EditablePublicContentTestFactory.CreateContent(
            requiresHumanReview: false, key: "home.footer", id: original.Id);

        // Act
        var result = await store.AddContent(other, ct);
        var saved = await store.ListOverviewPage(null, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldBe(PublicContentErrors.KeyCannotChange().ErrorDetails);
        var entry = saved.Items.ShouldHaveSingleItem();
        entry.Key.ShouldBe(original.Key);
        entry.PublicationState.ShouldBe(nameof(PublicContentPublicationState.ReviewRequired));
    }

    [Fact]
    public async Task Store_preserves_published_state_when_replacement_is_published()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var original = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: true);
        var replacement = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, id: original.Id);
        var publish = replacement.Publish();
        publish.IsSuccess.ShouldBeTrue();

        // Act
        await store.AddContent(original, TestContext.Current.CancellationToken);
        var replaced = original.ReplaceWith(replacement);
        var updated = await store.UpdateContent(original, TestContext.Current.CancellationToken);
        dbContext.ChangeTracker.Clear();
        var saved = await store.GetContent(replacement.Key, TestContext.Current.CancellationToken);

        // Assert
        replaced.IsSuccess.ShouldBeTrue();
        updated.IsSuccess.ShouldBeTrue();
        _ = saved.ShouldNotBeNull();
        saved.PublicationState.ShouldBe(replacement.PublicationState);
    }

    [Fact]
    public async Task Store_matches_keys_case_insensitively_through_canonical_casing()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var content = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, key: "Home.Hero");

        // Act
        await store.AddContent(content, TestContext.Current.CancellationToken);
        var saved = await store.GetContent("HOME.HERO", TestContext.Current.CancellationToken);

        // Assert
        _ = saved.ShouldNotBeNull();
        saved.Id.ShouldBe(content.Id);
    }

    [Fact]
    public async Task Store_pages_the_content_overview_in_key_order()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        var second = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, key: "section-b");
        var first = EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false, key: "section-a");

        // Act
        await store.AddContent(second, TestContext.Current.CancellationToken);
        await store.AddContent(first, TestContext.Current.CancellationToken);
        var saved = await store.ListOverviewPage(null, TestContext.Current.CancellationToken);

        // Assert
        saved.Items.ShouldMatchCollection(content => content.Key.ShouldBe(first.Key), content => content.Key.ShouldBe(second.Key));
    }

}
