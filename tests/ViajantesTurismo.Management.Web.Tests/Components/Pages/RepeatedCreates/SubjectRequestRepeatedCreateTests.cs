using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers the open-request form when it is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class SubjectRequestRepeatedCreateTests : BunitContext
{
    private const string CustomerId = "0199f0aa-0000-7000-8000-0000000000a1";

    public SubjectRequestRepeatedCreateTests()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
    }

    [Fact]
    public async Task A_request_sent_again_without_changes_is_reported_as_opened()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<SubjectRequests>();
        await cut.WaitForElement("#subject-request-customer").InputAsync(new ChangeEventArgs { Value = CustomerId });
        await cut.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "case-1" });
        api.LosesNextReply = true;
        await cut.Find("button:contains('Open request')").ClickAsync();

        // Act
        await cut.Find("button:contains('Open request')").ClickAsync();

        // Assert
        cut.Find("[role='status']").TextContent.ShouldContain("The request was opened.", StringComparison.Ordinal);
        cut.Find("#subject-request-reference").GetAttribute("value").ShouldBe(string.Empty);
    }

    [Fact]
    public async Task A_request_changed_before_it_is_sent_again_links_to_the_saved_request()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<SubjectRequests>();
        await cut.WaitForElement("#subject-request-customer").InputAsync(new ChangeEventArgs { Value = CustomerId });
        await cut.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "case-1" });
        api.LosesNextReply = true;
        await cut.Find("button:contains('Open request')").ClickAsync();
        await cut.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "case-2" });

        // Act
        await cut.Find("button:contains('Open request')").ClickAsync();

        // Assert
        var rowId = $"subject-request-{api.OnlyRecord()["id"]}";
        var notice = cut.Find("[role='alert']");
        notice.TextContent.ShouldContain("An earlier version of this request was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/privacy/subject-requests#{rowId}");
        cut.Find($"#{rowId}").TextContent.ShouldContain("case-1", StringComparison.Ordinal);
        cut.Find("#subject-request-customer").GetAttribute("value").ShouldBe(CustomerId);
        cut.Find("#subject-request-reference").GetAttribute("value").ShouldBe("case-2");
        cut.Markup.ShouldNotContain("The request was opened.", StringComparison.Ordinal);
    }
}
