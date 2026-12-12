using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using SharedKernel.Testing;
using SharedKernel.Testing.Playwright;
using ViajantesTurismo.Management.Web.Services;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>
/// Repeats the Management Web image and connection policy checks of <see cref="ContentSecurityPolicyBrowserTests" /> in
/// Firefox and WebKit. Each engine runs only when <c>VT_BROWSER_ENGINES</c> selects it.
/// </summary>
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.System)]
[TestHost(TestHost.Browser)]
public sealed class ContentSecurityPolicyOtherEngineTests : ManagementWebBrowserTestBase
{
    private const string CountryFormPath = "/customers/create/personal-info";

    public ContentSecurityPolicyOtherEngineTests()
    {
        Registrations.AddSingleton<ICountryService, FakeCountryBrowserService>();
    }

    [Theory]
    [InlineData(OtherBrowserEngines.Firefox, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.FirefoxSelected))]
    [InlineData(OtherBrowserEngines.WebKit, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.WebKitSelected))]
    public async Task The_circuit_connects_over_a_same_origin_web_socket_and_the_page_reports_no_violation(string engine)
    {
        // Arrange
        await using var other = await OtherEnginePage.Open(Playwright, engine);
        var sockets = new List<string>();
        other.Page.WebSocket += (_, socket) => sockets.Add(socket.Url);
        using var recorder = await CspViolationRecorder.Start(other.Page);
        await other.GotoInteractive(new Uri(BaseUri, CountryFormPath));

        // Act
        await other.Page.Locator("#nationality").ClickAsync();

        // Assert
        await Expect(other.Page.GetByPlaceholder("Search countries...")).ToBeVisibleAsync();
        await Expect(other.Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Portugal" })).ToBeVisibleAsync();
        sockets.ShouldNotBeEmpty();
        sockets.ShouldAllSatisfy(socket => socket.ShouldStartWith($"ws://{BaseUri.Authority}/_blazor", StringComparison.Ordinal));
        var violations = await recorder.Violations();
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(OtherBrowserEngines.Firefox, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.FirefoxSelected))]
    [InlineData(OtherBrowserEngines.WebKit, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.WebKitSelected))]
    public async Task The_flag_of_a_listed_country_loads_from_the_site(string engine)
    {
        // Arrange
        await using var other = await OtherEnginePage.Open(Playwright, engine);
        await other.GotoInteractive(new Uri(BaseUri, CountryFormPath));
        await other.Page.Locator("#nationality").ClickAsync();
        await Expect(other.Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Portugal" })).ToBeVisibleAsync();

        // Act
        var address = await ContentSecurityPolicyProbe.BackgroundImageOf(other.Page, ".fi-pt");
        var flag = await ContentSecurityPolicyProbe.LoadImageFrom(other.Page, address);

        // Assert
        address.ShouldBe(new Uri(BaseUri, ContentSecurityPolicyProbe.FlagImagePath).AbsoluteUri);
        flag.ShouldBe(ContentSecurityPolicyProbe.Loaded);
    }

    [Theory]
    [InlineData(OtherBrowserEngines.Firefox, ContentSecurityPolicyProbe.OtherOriginImage, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.FirefoxSelected))]
    [InlineData(OtherBrowserEngines.Firefox, ContentSecurityPolicyProbe.FormerFlagHostImage, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.FirefoxSelected))]
    [InlineData(OtherBrowserEngines.WebKit, ContentSecurityPolicyProbe.OtherOriginImage, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.WebKitSelected))]
    [InlineData(OtherBrowserEngines.WebKit, ContentSecurityPolicyProbe.FormerFlagHostImage, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.WebKitSelected))]
    public async Task An_image_from_another_origin_is_refused(string engine, string address)
    {
        // Arrange
        await using var other = await OtherEnginePage.Open(Playwright, engine);
        await ContentSecurityPolicyProbe.AnswerImagesLocally(other.Page);
        await other.GotoInteractive(new Uri(BaseUri, CountryFormPath));

        // Act
        var image = await ContentSecurityPolicyProbe.LoadImageFrom(other.Page, address);

        // Assert
        image.ShouldBe("img-src");
    }

    [Theory]
    [InlineData(OtherBrowserEngines.Firefox, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.FirefoxSelected))]
    [InlineData(OtherBrowserEngines.WebKit, Skip = OtherBrowserEngines.Setup, SkipType = typeof(OtherBrowserEngines), SkipUnless = nameof(OtherBrowserEngines.WebKitSelected))]
    public async Task A_web_socket_to_another_origin_is_refused(string engine)
    {
        // Arrange
        await using var other = await OtherEnginePage.Open(Playwright, engine);
        await other.GotoInteractive(new Uri(BaseUri, CountryFormPath));

        // Act
        var socket = await ContentSecurityPolicyProbe.OpenSocketTo(other.Page, ContentSecurityPolicyProbe.OtherOriginSocket);

        // Assert
        socket.ShouldBe("connect-src");
    }
}
