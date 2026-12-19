using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers the customer wizard when it is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CustomerRepeatedCreateTests : BunitContext
{
    private const string NotSavedYet = "An earlier version of this customer was saved. Your latest changes are not saved yet.";

    private readonly CustomerCreationState state = new();

    public CustomerRepeatedCreateTests()
    {
        CustomerCreationStateTestHelper.SeedCompletedState(state);
        Services.AddSingleton(state);
    }

    [Fact]
    public async Task A_customer_sent_again_without_changes_opens_the_saved_customer()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var id = state.CustomerId;
        var cut = Render<Review>();
        api.LosesNextReply = true;
        await cut.Find("button:contains('Create Customer')").ClickAsync();

        // Act
        await cut.Find("button:contains('Create Customer')").ClickAsync();

        // Assert
        api.PageAddress.ShouldEndWith($"/customers/{id}", StringComparison.Ordinal);
        state.PersonalInfo.ShouldBeNull();
    }

    [Fact]
    public async Task A_customer_changed_in_another_step_is_not_reported_as_saved()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var firstVisit = Render<Review>();
        api.LosesNextReply = true;
        await firstVisit.Find("button:contains('Create Customer')").ClickAsync();
        state.SetIdentificationInfo(new IdentificationInfoFormModel { NationalId = "987654321", IdNationality = "Brazil" });
        var cut = Render<Review>();
        var address = api.PageAddress;

        // Act
        await cut.Find("button:contains('Create Customer')").ClickAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.Trim().ShouldBe(NotSavedYet);
        cut.FindAll("button:contains('Save changes')").ShouldHaveCount(1);
        cut.Markup.ShouldContain("987654321", StringComparison.Ordinal);
        state.IdentificationInfo.ShouldNotBeNull().NationalId.ShouldBe("987654321");
        api.PageAddress.ShouldBe(address);
    }

    [Fact]
    public async Task Save_changes_updates_the_saved_customer_and_opens_it()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var id = state.CustomerId;
        var cut = Render<Review>();
        await CustomerRepeatedCreateActions.ReachNotSavedYet(cut, state, api);

        // WHY: the API stores its own form of an e-mail address and of a phone number. That is not a change by someone else.
        var contact = api.OnlyRecord()["contactInfo"].ShouldNotBeNull();
        contact["email"] = "ana.silva@example.com";
        contact["mobile"] = "+5511999999999";

        // Act
        await cut.Find("button:contains('Save changes')").ClickAsync();

        // Assert
        api.PageAddress.ShouldEndWith($"/customers/{id}", StringComparison.Ordinal);
        api.OnlyRecord()["identificationInfo"].ShouldNotBeNull()["nationalId"].ShouldNotBeNull().GetValue<string>().ShouldBe("987654321");
        api.Writes.ShouldContain($"PUT /api/v1/customers/{id}");
        state.PersonalInfo.ShouldBeNull();
        state.Create.HasEarlierVersion.ShouldBeFalse();
    }

    [Fact]
    public async Task Save_changes_does_not_overwrite_what_someone_else_changed()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var id = state.CustomerId;
        var cut = Render<Review>();
        await CustomerRepeatedCreateActions.ReachNotSavedYet(cut, state, api);
        api.OnlyRecord()["address"].ShouldNotBeNull()["city"] = "Santos";

        // Act
        await cut.Find("button:contains('Save changes')").ClickAsync();

        // Assert
        cut.Find("[role='alert']").TextContent
            .ShouldContain("This customer was changed by someone else after it was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        cut.Find("[role='alert'] a").GetAttribute("href").ShouldBe($"/customers/{id}");
        api.Writes.ShouldNotContain(write => write.StartsWith("PUT", StringComparison.Ordinal));
        state.IdentificationInfo.ShouldNotBeNull().NationalId.ShouldBe("987654321");
    }

    [Fact]
    public async Task A_refused_update_keeps_the_wizard_and_says_that_the_changes_are_not_saved()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<Review>();
        await CustomerRepeatedCreateActions.ReachNotSavedYet(cut, state, api);
        api.NextRefusal = () => new HttpResponseMessage(HttpStatusCode.BadRequest);

        // Act
        await cut.Find("button:contains('Save changes')").ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").Select(alert => alert.TextContent.Trim())
            .ShouldBe(["We couldn't save your changes right now. Please try again.", NotSavedYet]);
        state.IdentificationInfo.ShouldNotBeNull().NationalId.ShouldBe("987654321");
    }
}
