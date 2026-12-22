using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class OutboxDeliveryRouteTests : BunitContext
{
    [Fact]
    public void Rendering_again_on_the_same_route_does_not_read_the_outbox_again()
    {
        // Arrange
        const string empty = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""";
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 13, 59, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
        using var admin = AdminOperationsScenario.Messaging(this, empty);
        var page = Render<OutboxDelivery>();
        var readsAfterFirstRender = admin.Requests.Count;

        // Act
        page.Render();

        // Assert
        readsAfterFirstRender.ShouldBe(1);
        admin.Requests.Count.ShouldBe(1);
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }
}
