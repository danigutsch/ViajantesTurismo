using SharedKernel.Testing;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Components.Pages;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

[TestScope(TestScope.Component)]
public sealed class AboutPageTests : BunitContext
{
    [Fact]
    [Trait(TestTraitNames.CategoryName, "Regression")]
    public void Displays_the_effective_host_environment()
    {
        // Arrange
        Services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("ViajantesTurismo.Management.Web") { EnvironmentName = "TemporalTests" });

        // Act
        var cut = Render<About>();

        // Assert
        cut.Markup.ShouldContain("TemporalTests", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_static_about_content_and_dashboard_link()
    {
        // Arrange
        Services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("ViajantesTurismo.Management.Web"));

        // Act
        var cut = Render<About>();

        // Assert
        cut.Markup.ShouldContain("About ViajantesTurismo Admin Portal", StringComparison.Ordinal);
        cut.Markup.ShouldContain("Application Information", StringComparison.Ordinal);
        cut.Markup.ShouldContain("support@viajantesturismo.example", StringComparison.Ordinal);
        cut.Markup.ShouldContain("Back to Dashboard", StringComparison.Ordinal);
        cut.Find("a.btn.btn-primary").GetAttribute("href").ShouldBe("/");
    }
}
