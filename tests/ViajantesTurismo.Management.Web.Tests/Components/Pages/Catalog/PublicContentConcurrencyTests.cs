using SharedKernel.Testing;
using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Covers saves of the content editor that meet another version of the entry.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PublicContentConcurrencyTests : BunitContext
{
    private readonly FakePublicContentApiClient api = new() { Content = [PublicContentTestsHelpers.CreateContent("HOME.HERO")] };

    /// <summary>Registers the fake content API.</summary>
    public PublicContentConcurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IPublicContentApiClient>(api);
    }

    [Fact]
    public async Task An_entry_that_someone_else_changed_is_not_overwritten_and_the_text_stays()
    {
        // Arrange
        var cut = await PublicContentActions.Open(this, "HOME.HERO");
        api.ChangeStored("HOME.HERO", "Their title");

        // Act
        await PublicContentActions.SaveTitle(cut, "My title");
        await cut.Find("form").SubmitAsync();

        // Assert
        var alert = cut.FindAll("[role='alert']").ShouldHaveSingleItem();
        alert.TextContent.ShouldContain(
            "This public content entry was changed after you opened it. Your changes are not saved.", StringComparison.Ordinal);
        var link = cut.Find("[role='alert'] a");
        link.GetAttribute("href").ShouldBe("/catalog/content?key=HOME.HERO");
        link.GetAttribute("target").ShouldBe("_blank");
        cut.Find("#en-us-title").GetAttribute("value").ShouldBe("My title");
        api.Content.ShouldHaveSingleItem().Variants.Select(variant => variant.Title).Distinct().ShouldHaveSingleItem().ShouldBe("Their title");
        cut.Markup.ShouldNotContain("Public content saved", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_save_of_the_open_entry_names_the_version_that_the_last_one_stored()
    {
        // Arrange
        var cut = await PublicContentActions.Open(this, "HOME.HERO");

        // Act
        await PublicContentActions.SaveTitle(cut, "First title");
        await PublicContentActions.SaveTitle(cut, "Second title");

        // Assert
        api.SentEntityTags.ShouldBe(["\"1\"", "\"2\""]);
        cut.Find("[role='status'].alert-success").TextContent.ShouldBe("Public content saved.");
    }

    [Fact]
    public async Task An_edit_after_a_lost_reply_is_stored()
    {
        // Arrange
        var cut = await PublicContentActions.Open(this, "HOME.HERO");
        api.LoseNextReply = true;
        await PublicContentActions.SaveTitle(cut, "First title");

        // Act
        await PublicContentActions.SaveTitle(cut, "Second title");

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        api.SavedRequest.ShouldNotBeNull().Variants.First().Title.ShouldBe("Second title");
        api.SentEntityTags.ShouldBe(["\"1\"", "\"1\"", "\"2\""]);
    }

    [Fact]
    public async Task A_new_entry_sent_again_after_a_lost_reply_is_stored_once()
    {
        // Arrange
        var cut = Render<PublicContent>();
        api.LoseNextReply = true;
        await PublicContentActions.FillNewEntry(cut, "home.footer");
        await cut.Find("form").SubmitAsync();

        // Act
        await cut.Find("form").SubmitAsync();
        await PublicContentActions.SaveTitle(cut, "Second title");

        // Assert
        cut.Find("[role='status'].alert-success").TextContent.ShouldBe("Public content saved.");
        api.SentEntityTags.ShouldBe([null, null, "\"1\""]);
        api.SentIds.Distinct().ShouldHaveSingleItem();
        api.Content.ShouldHaveCount(2);
    }

    [Fact]
    public async Task Changes_made_after_the_lost_reply_of_a_new_entry_are_saved_with_the_next_click()
    {
        // Arrange
        var cut = Render<PublicContent>();
        api.LoseNextReply = true;
        await PublicContentActions.FillNewEntry(cut, "home.footer");
        await cut.Find("form").SubmitAsync();

        // Act
        await PublicContentActions.SaveTitle(cut, "Second title");
        var notice = cut.FindAll("[role='alert']").ShouldHaveSingleItem().TextContent.Trim();
        var typed = cut.Find("#en-us-title").GetAttribute("value");
        await cut.Find("form").SubmitAsync();

        // Assert
        notice.ShouldBe("An earlier version of this public content entry was saved. Your latest changes are not saved yet.");
        typed.ShouldBe("Second title");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        api.SavedRequest.ShouldNotBeNull().Variants.First().Title.ShouldBe("Second title");
    }

    [Fact]
    public void A_link_with_a_key_opens_the_entry()
    {
        // Arrange
        this.GetNavigationManager().NavigateTo("/catalog/content?key=HOME.HERO");

        // Act
        var cut = Render<PublicContent>();

        // Assert
        cut.WaitForAssertion(() => cut.Find("#en-us-title").GetAttribute("value").ShouldBe("Welcome"));
        cut.Find("#content-key").GetAttribute("value").ShouldBe("HOME.HERO");
    }
}
