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
    public async Task The_skip_link_moves_focus_to_the_main_content()
    {
        // Arrange
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        AddAuthorization();
        SetRendererInfo(new RendererInfo("Server", true));
        var cut = Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, "Healthy page"));
        var invocationsBefore = JSInterop.Invocations.Count;

        // Act
        await cut.Find("a.skip-link").ClickAsync();

        // Assert
        var focus = JSInterop.VerifyFocusAsyncInvoke();
        JSInterop.Invocations.Count.ShouldBe(invocationsBefore + 1);
        string.IsNullOrWhiteSpace(focus.Arguments[0].ShouldBeOfType<ElementReference>().Id).ShouldBeFalse();
    }
}
