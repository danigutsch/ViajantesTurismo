using SharedKernel.Testing;
using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Components.Layout;

namespace ViajantesTurismo.Management.Web.Tests.Components.Layout;

[TestScope(TestScope.Component)]
public sealed class MainLayoutInteractivityTests : BunitContext
{
    public MainLayoutInteractivityTests()
    {
        Services.AddUiFailureReporting();
        Services.AddSingleton(TimeProvider.System);
        AddAuthorization();
    }

    [Fact]
    public void Prerendered_page_blocks_interaction_until_the_renderer_is_interactive()
    {
        // Arrange
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", false));

        // Act
        var cut = Render<MainLayout>();

        // Assert
        var page = cut.Find("div.page");
        page.GetAttribute("inert").ShouldBe("inert");
        page.GetAttribute("aria-busy").ShouldBe("true");
        page.GetAttribute("data-interactive").ShouldBe("false");
    }

    [Fact]
    public void Interactive_page_marks_application_ready_for_startup_status()
    {
        // Arrange
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));

        // Act
        var cut = Render<MainLayout>();

        // Assert
        var page = cut.Find("div.page");
        page.HasAttribute("inert").ShouldBeFalse();
        page.GetAttribute("aria-busy").ShouldBe("false");
        page.GetAttribute("data-interactive").ShouldBe("true");
    }
}
