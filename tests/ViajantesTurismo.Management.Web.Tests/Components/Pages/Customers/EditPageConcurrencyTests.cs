using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Covers an edit of a customer who changed after the page opened the record.</summary>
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
        api.OnlyRecord()["address"].ShouldNotBeNull()["city"] = "Santos";

        // Act
        await cut.Find("#firstName").ChangeAsync("Beatriz");
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent
            .ShouldContain("This customer was changed after you opened it. Your changes are not saved.", StringComparison.Ordinal);
        cut.Find("[role='alert'] a").GetAttribute("href").ShouldBe($"/customers/{api.OnlyRecord()["id"]}");
        cut.Find("[role='alert'] a").GetAttribute("target").ShouldBe("_blank");
        cut.Find("#firstName").GetAttribute("value").ShouldBe("Beatriz");
        EditPageActions.StoredFirstName(api).ShouldBe("Ana");
    }

    [Fact]
    public async Task A_new_version_with_the_same_details_does_not_stop_the_edit()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());

        // Act
        await cut.Find("#firstName").ChangeAsync("Beatriz");
        var submit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Customer updated successfully!", StringComparison.Ordinal));
        var updates = api.Writes.Count(write => write.StartsWith("PUT", StringComparison.Ordinal));
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await submit;

        // Assert
        updates.ShouldBe(2);
        EditPageActions.StoredFirstName(api).ShouldBe("Beatriz");
    }

    [Fact]
    public async Task A_customer_that_can_no_longer_be_read_keeps_the_typed_values()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());
        api.ReadFailure = HttpStatusCode.ServiceUnavailable;

        // Act
        await cut.Find("#firstName").ChangeAsync("Beatriz");
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe("We couldn't update the customer right now. Please try again.");
        cut.Find("#firstName").GetAttribute("value").ShouldBe("Beatriz");
        EditPageActions.StoredFirstName(api).ShouldBe("Ana");
    }

    [Fact]
    public async Task A_customer_removed_after_the_page_opened_it_is_named_as_the_reason()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = await EditPageActions.Open(this, Xunit.TestContext.Current.CancellationToken);
        LostReplyAdminApi.RaiseVersion(api.OnlyRecord());
        api.ReadFailure = HttpStatusCode.NotFound;

        // Act
        await cut.Find("#firstName").ChangeAsync("Beatriz");
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe("This customer was removed after you opened it. Your changes are not saved.");
        cut.Find("#firstName").GetAttribute("value").ShouldBe("Beatriz");
    }
}
