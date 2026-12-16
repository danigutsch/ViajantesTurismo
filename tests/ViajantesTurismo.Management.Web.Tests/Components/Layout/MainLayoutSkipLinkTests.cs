using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Layout;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Layout;

[TestScope(TestScope.Component)]
public sealed class MainLayoutSkipLinkTests : BunitContext
{
    [Fact]
    public void The_skip_link_names_the_main_content_of_the_current_page()
    {
        // Arrange
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        AddAuthorization();
        SetRendererInfo(new RendererInfo("Server", true));

        // Act
        var cut = Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "Healthy page"));

        // Assert
        cut.Find("a.skip-link").GetAttribute("href").ShouldNotBeNull().EndsWith("#main-content", StringComparison.Ordinal).ShouldBeTrue();
        cut.Find("a.skip-link").GetAttribute("target").ShouldBe("_top");
        cut.FindAll("main#main-content[tabindex='-1']").ShouldHaveSingleItem();
    }
}
