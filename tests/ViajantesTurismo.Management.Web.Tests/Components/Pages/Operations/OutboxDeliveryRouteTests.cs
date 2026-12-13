using System.Net;
using SharedKernel.Testing;
using SharedKernel.Testing.Http;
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
        using var transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(empty, HttpStatusCode.OK));
        using var client = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        Services.AddSingleton<IMessagingHealthApiClient>(new MessagingHealthApiClient(client));
        var page = Render<OutboxDelivery>();
        var readsAfterFirstRender = transport.Requests.Count;

        // Act
        page.Render();

        // Assert
        readsAfterFirstRender.ShouldBe(1);
        transport.Requests.Count.ShouldBe(1);
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }
}
