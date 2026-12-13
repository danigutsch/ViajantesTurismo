using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Covers an edit of a tour that changed after the page opened it.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPageConcurrencyTests : BunitContext
{
    [Fact]
    public async Task Details_that_someone_else_changed_are_not_overwritten()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        api.OnlyRecord()["price"] = 1750;

        // Act
        await EditPageActions.SaveName(cut, "Cuba by bicycle");

        // Assert
        var alert = cut.Find("[role='alert']");
        alert.TextContent.ShouldContain("This tour was changed after you opened it. Your changes are not saved.", StringComparison.Ordinal);
        var link = cut.Find("[role='alert'] a");
        link.GetAttribute("href").ShouldBe($"/tours/{api.OnlyRecord()["id"]}");
        link.GetAttribute("target").ShouldBe("_blank");
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
        EditPageActions.StoredName(api).ShouldBe("Cuba Adventure");
        cut.Markup.ShouldNotContain("Tour updated successfully!", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_notice_stays_true_when_the_edit_is_sent_again()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        api.OnlyRecord()["price"] = 1750;
        await EditPageActions.SaveName(cut, "Cuba by bicycle");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldHaveSingleItem().TextContent.ShouldContain("Your changes are not saved.", StringComparison.Ordinal);
        EditPageActions.StoredName(api).ShouldBe("Cuba Adventure");
    }

    [Fact]
    public async Task A_booking_added_by_someone_else_does_not_stop_the_edit()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());

        // Act
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");
        var submit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Tour updated successfully!", StringComparison.Ordinal));
        var updates = api.Writes.Count(write => write.StartsWith("PUT", StringComparison.Ordinal));
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await submit;

        // Assert
        updates.ShouldBe(2);
        EditPageActions.StoredName(api).ShouldBe("Cuba by bicycle");
        cut.Markup.ShouldNotContain("Your changes are not saved", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_edit_is_sent_again_only_once()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());
        api.BeforeNextUpdate = _ => api.BeforeNextUpdate = LostReplyAdminApi.RaiseVersion;

        // Act
        await EditPageActions.SaveName(cut, "Cuba by bicycle");

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("Your changes are not saved.", StringComparison.Ordinal);
        api.Writes.Count(write => write.StartsWith("PUT", StringComparison.Ordinal)).ShouldBe(2);
        EditPageActions.StoredName(api).ShouldBe("Cuba Adventure");
    }

    [Fact]
    public async Task A_tour_removed_after_the_page_opened_it_is_named_as_the_reason()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());
        api.ReadFailure = HttpStatusCode.NotFound;

        // Act
        await EditPageActions.SaveName(cut, "Cuba by bicycle");

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe("This tour was removed after you opened it. Your changes are not saved.");
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
    }

    [Fact]
    public async Task A_change_by_someone_else_that_goes_back_to_the_opened_details_is_not_overwritten()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");
        var submit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Tour updated successfully!", StringComparison.Ordinal));
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await submit;
        api.OnlyRecord()["name"] = "Cuba Adventure";
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());

        // Act
        await EditPageActions.SaveName(cut, "Cuba by e-bike");

        // Assert
        cut.Markup.ShouldContain("This tour was changed after you opened it. Your changes are not saved.", StringComparison.Ordinal);
        EditPageActions.StoredName(api).ShouldBe("Cuba Adventure");
    }

    [Fact]
    public async Task An_edit_whose_reply_was_lost_can_be_changed_and_saved()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        api.LosesNextReply = true;
        await EditPageActions.SaveName(cut, "Cuba by bicycle");
        var afterLostReply = cut.Find("[role='alert']").TextContent;

        // Act
        await cut.Find("#name").ChangeAsync("Cuba by e-bike");
        var submit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Tour updated successfully!", StringComparison.Ordinal));
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await submit;

        // Assert
        afterLostReply.ShouldBe("We couldn't update the tour right now. Please try again.");
        EditPageActions.StoredName(api).ShouldBe("Cuba by e-bike");
    }
}
