using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using SharedKernel.Testing;
using SharedKernel.Testing.Playwright;
using ViajantesTurismo.Management.Web.Services;

namespace ViajantesTurismo.HostedTests.Management.Browser;

/// <summary>
/// Browser checks of the Management Web image and connection policies: the Blazor circuit connects over a same-origin
/// WebSocket, the flag images of the pinned stylesheet load, and other remote images and sockets are refused.
/// </summary>
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.System)]
[TestHost(TestHost.Browser)]
public sealed class ContentSecurityPolicyBrowserTests : ManagementWebBrowserTestBase
{
    private const string CountryFormPath = "/customers/create/personal-info";

    public ContentSecurityPolicyBrowserTests()
    {
        Registrations.AddSingleton<ICountryService, FakeCountryBrowserService>();
    }

    [Fact]
    public async Task The_circuit_connects_over_a_same_origin_web_socket_and_the_page_reports_no_violation()
    {
        // Arrange
        var sockets = new List<string>();
        Page.WebSocket += (_, socket) => sockets.Add(socket.Url);
        using var recorder = await CspViolationRecorder.Start(Page);
        await NavigateTo(CountryFormPath);

        // Act
        await Page.Locator("#nationality").ClickAsync();

        // Assert
        await Expect(Page.GetByPlaceholder("Search countries...")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Portugal" })).ToBeVisibleAsync();
        sockets.ShouldNotBeEmpty();
        sockets.ShouldAllSatisfy(socket => socket.ShouldStartWith($"ws://{BaseUri.Authority}/_blazor", StringComparison.Ordinal));
        var violations = await recorder.Violations();
        violations.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_flag_image_of_the_pinned_stylesheet_loads()
    {
        // Arrange
        await ContentSecurityPolicyProbe.AnswerImagesLocally(Page);
        await NavigateTo(CountryFormPath);

        // Act
        var flag = await ContentSecurityPolicyProbe.LoadImageFrom(Page, ContentSecurityPolicyProbe.FlagImage);

        // Assert
        flag.ShouldBe(ContentSecurityPolicyProbe.Loaded);
    }

    [Theory]
    [InlineData(ContentSecurityPolicyProbe.OtherOriginImage)]
    [InlineData(ContentSecurityPolicyProbe.OtherPackageImage)]
    public async Task An_image_outside_the_site_and_the_flag_folder_is_refused(string address)
    {
        // Arrange
        await ContentSecurityPolicyProbe.AnswerImagesLocally(Page);
        await NavigateTo(CountryFormPath);

        // Act
        var image = await ContentSecurityPolicyProbe.LoadImageFrom(Page, address);

        // Assert
        image.ShouldBe("img-src");
    }

    [Fact]
    public async Task A_web_socket_to_another_origin_is_refused()
    {
        // Arrange
        await NavigateTo(CountryFormPath);

        // Act
        var socket = await ContentSecurityPolicyProbe.OpenSocketTo(Page, ContentSecurityPolicyProbe.OtherOriginSocket);

        // Assert
        socket.ShouldBe("connect-src");
    }
}
