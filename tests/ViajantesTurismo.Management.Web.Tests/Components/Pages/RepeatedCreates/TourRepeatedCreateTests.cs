using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers a tour form that is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class TourRepeatedCreateTests : BunitContext
{
    private const string NotSavedYet = "An earlier version of this tour was saved. Your latest changes are not saved yet.";
    private const string ChangedByOthers = "This tour was changed by someone else after it was saved. Your latest changes are not saved.";

    [Fact]
    public async Task A_tour_sent_again_without_changes_is_reported_as_created()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        api.LosesNextReply = true;
        await CreateFormActions.SubmitTour(cut);

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("An earlier version", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tour_changed_before_it_is_sent_again_is_not_reported_as_created()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        api.LosesNextReply = true;
        await CreateFormActions.SubmitTour(cut);
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe(NotSavedYet);
        cut.Find("button[type='submit']").TextContent.Trim().ShouldBe("Save changes");
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
        cut.Find("#services").GetAttribute("value").ShouldBe("Hotel");
        cut.Markup.ShouldNotContain("Tour created successfully!", StringComparison.Ordinal);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba Adventure");
    }

    [Fact]
    public async Task Save_changes_updates_the_tour_that_was_saved()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        cut.Find("a:contains('View Tour Details')").GetAttribute("href").ShouldBe($"/tours/{api.OnlyRecord()["id"]}");
        cut.Markup.ShouldNotContain("An earlier version", StringComparison.Ordinal);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba by bicycle");
        api.Writes.ShouldHaveSingleItem(write => write.StartsWith("PUT", StringComparison.Ordinal)).ShouldBe($"PUT /api/v1/tours/{api.OnlyRecord()["id"]}");
    }

    [Fact]
    public async Task Save_changes_does_not_overwrite_what_someone_else_changed()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.OnlyRecord()["price"] = 1750;

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain(ChangedByOthers, StringComparison.Ordinal);
        cut.Find("[role='alert'] a").TextContent.ShouldBe("Open the saved tour in a new tab");
        cut.Find("[role='alert'] a").GetAttribute("href").ShouldBe($"/tours/{api.OnlyRecord()["id"]}");
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba Adventure");
        api.Writes.ShouldNotContain(write => write.StartsWith("PUT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Save_changes_does_not_overwrite_a_change_between_its_check_and_its_update()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.BeforeNextUpdate = static record => record["price"] = 1750;

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain(ChangedByOthers, StringComparison.Ordinal);
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
        api.OnlyRecord()["price"].ShouldNotBeNull().GetValue<int>().ShouldBe(1750);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba Adventure");
    }

    [Fact]
    public async Task Save_changes_shows_the_fields_that_the_API_refused_and_can_then_succeed()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.NextRefusal = () => LostReplyAdminApi.ValidationProblem("Name", "The name is reserved.");

        // Act
        await cut.Find("form").SubmitAsync();
        var refused = cut.Markup;
        var typed = cut.Find("#name").GetAttribute("value");
        await cut.Find("#name").ChangeAsync("Cuba by e-bike");
        await cut.Find("form").SubmitAsync();

        // Assert
        refused.ShouldContain("Please correct the highlighted fields.", StringComparison.Ordinal);
        refused.ShouldContain("The name is reserved.", StringComparison.Ordinal);
        refused.ShouldContain(NotSavedYet, StringComparison.Ordinal);
        typed.ShouldBe("Cuba by bicycle");
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba by e-bike");
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task A_refused_update_keeps_the_changes_and_says_that_they_are_not_saved(HttpStatusCode status)
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.NextRefusal = () => new HttpResponseMessage(status);

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.FindAll("[role='alert']").Select(alert => alert.TextContent.Trim())
            .ShouldBe(["We couldn't save your changes right now. Please try again.", NotSavedYet]);
        cut.Find("#name").GetAttribute("value").ShouldBe("Cuba by bicycle");
        cut.Markup.ShouldNotContain("Tour created successfully!", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_changes_works_again_after_the_reply_to_an_update_was_lost()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.LosesNextReply = true;
        await cut.Find("form").SubmitAsync();
        await cut.Find("#name").ChangeAsync("Cuba by e-bike");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba by e-bike");
    }

    [Fact]
    public async Task Save_changes_updates_nothing_when_the_saved_tour_cannot_be_read()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        api.ReadFailure = HttpStatusCode.ServiceUnavailable;

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.FindAll("[role='alert']").Select(alert => alert.TextContent.Trim())
            .ShouldBe(["We couldn't save your changes right now. Please try again.", NotSavedYet]);
        api.Writes.ShouldNotContain(write => write.StartsWith("PUT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Changes_that_were_undone_need_no_update()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        await cut.Find("#name").ChangeAsync("Cuba Adventure");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        api.Writes.ShouldNotContain(write => write.StartsWith("PUT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_saved_tour_decides_when_two_different_versions_were_sent()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        api.LosesNextRequest = true;
        await CreateFormActions.SubmitTour(cut);
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");
        api.LosesNextReply = true;
        await cut.Find("form").SubmitAsync();

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("Cuba by bicycle");
    }

    [Fact]
    public async Task Changes_count_as_not_saved_when_the_saved_tour_cannot_be_read()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        api.LosesNextReply = true;
        await CreateFormActions.SubmitTour(cut);
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");
        api.ReadFailure = HttpStatusCode.ServiceUnavailable;

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe(NotSavedYet);
    }

    [Fact]
    public async Task Spaces_that_the_API_removes_are_not_a_change()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        api.LosesNextReply = true;
        await CreateFormActions.SubmitTour(cut);
        await cut.Find("#name").ChangeAsync(" Cuba  Adventure ");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_tour_starts_without_the_earlier_version()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Add>();
        await TourRepeatedCreateActions.ReachNotSavedYet(cut, api);
        await cut.Find("form").SubmitAsync();

        // Act
        await cut.Find("button:contains('Create Another Tour')").ClickAsync();

        // Assert
        cut.Find("button[type='submit']").TextContent.Trim().ShouldBe("Create Tour");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
    }
}
