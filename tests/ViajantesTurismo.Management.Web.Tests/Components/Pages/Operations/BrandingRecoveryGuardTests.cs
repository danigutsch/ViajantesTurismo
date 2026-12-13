using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BrandingRecoveryGuardTests : BunitContext
{
    private const string Unknown = "The request outcome is unknown. You can resend the same confirmed request.";
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public void The_status_says_it_is_loading_and_offers_no_action_until_it_arrives()
    {
        // Arrange
        var api = new GatedBrandingRecoveryApiClient(new GetBrandingProjectionRecoveryDto { IsRecovering = false }) { ReadGate = _gate.Task };
        Services.AddSingleton<IBrandingProjectionRecoveryApiClient>(api);

        // Act
        var page = Render<BrandingRecovery>();
        var whileLoading = page.Find("section[aria-label='Projection status']").TextContent;
        var refreshDisabled = page.Find("section[aria-label='Projection status'] button").HasAttribute("disabled");
        var actionsWhileLoading = page.FindAll("section[aria-label='Begin recovery']").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading the projection status…", StringComparison.Ordinal);
        refreshDisabled.ShouldBeTrue();
        actionsWhileLoading.ShouldBe(0);
        page.WaitForAssertion(() => page.FindAll("section[aria-label='Begin recovery']").Count.ShouldBe(1));
        page.Find("section[aria-label='Projection status']").TextContent.ShouldContain("No projection held", StringComparison.Ordinal);
        page.Find("section[aria-label='Projection status'] button").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task A_second_begin_confirmation_while_the_first_is_in_flight_sends_nothing_more()
    {
        // Arrange
        var api = new GatedBrandingRecoveryApiClient(new GetBrandingProjectionRecoveryDto { IsRecovering = false });
        Services.AddSingleton<IBrandingProjectionRecoveryApiClient>(api);
        var page = Render<BrandingRecovery>();
        await page.Find("#branding-recovery-begin-reason").InputAsync(new ChangeEventArgs { Value = "Projection lost after restore" });
        var confirm = page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery");
        api.ActionGate = _gate.Task;
        var first = confirm.ClickAsync();
        page.WaitForAssertion(() => api.BeginRequests.ShouldBe(1));

        // Act
        await confirm.ClickAsync();
        _gate.SetResult();
        await first;

        // Assert
        api.BeginRequests.ShouldBe(1);
        page.WaitForAssertion(() => page.Find("[role='alert']").TextContent.ShouldBe(Unknown));
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Resend same request").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task A_second_reseed_confirmation_while_the_first_is_in_flight_sends_nothing_more()
    {
        // Arrange
        var api = new GatedBrandingRecoveryApiClient(new GetBrandingProjectionRecoveryDto
        {
            IsRecovering = true,
            RecoveringSince = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero),
        });
        Services.AddSingleton<IBrandingProjectionRecoveryApiClient>(api);
        var page = Render<BrandingRecovery>();
        await page.Find("#branding-reseed-event").InputAsync(new ChangeEventArgs { Value = "0199f0aa-0000-7000-8000-0000000000e1" });
        await page.Find("#branding-reseed-epoch").InputAsync(new ChangeEventArgs { Value = "0199f0aa-0000-7000-8000-0000000000e2" });
        await page.Find("#branding-reseed-revision").InputAsync(new ChangeEventArgs { Value = "1" });
        await page.Find("#branding-reseed-incident").InputAsync(new ChangeEventArgs { Value = "INC-42" });
        await page.Find("#branding-reseed-reason").InputAsync(new ChangeEventArgs { Value = "Republish the restored settings" });
        var confirm = page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm reseed authorization");
        api.ActionGate = _gate.Task;
        var first = confirm.ClickAsync();
        page.WaitForAssertion(() => api.ReseedRequests.ShouldBe(1));

        // Act
        await confirm.ClickAsync();
        _gate.SetResult();
        await first;

        // Assert
        api.ReseedRequests.ShouldBe(1);
        page.WaitForAssertion(() => page.Find("[role='alert']").TextContent.ShouldBe(Unknown));
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Resend same request").HasAttribute("disabled").ShouldBeFalse();
    }
}
