using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class OperationsPagesLoadingTests : BunitContext
{
    private const string EmptyPage = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""";
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public OperationsPagesLoadingTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 15, 0, TimeSpan.Zero)));
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task A_trace_says_it_is_running_and_cannot_be_started_again_until_every_source_answered()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this);
        HeldApi.HoldRegistered<ICatalogGalleryOperationsApiClient>(Services, _gate.Task);
        HeldApi.HoldRegistered<IMessagingHealthApiClient>(Services, _gate.Task);
        var page = Render<WorkflowTrace>();
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });

        // Act
        var tracing = page.Find("form").SubmitAsync();
        page.WaitForAssertion(() => page.Find("[role='status']").TextContent.ShouldBe("Tracing workflow…"));
        var disabledWhileTracing = page.Find("button[type='submit']").HasAttribute("disabled");
        var sagaWhileTracing = page.FindAll("section[aria-labelledby='workflow-saga-heading']").Count;
        _gate.SetResult();
        await tracing;

        // Assert
        disabledWhileTracing.ShouldBeTrue();
        sagaWhileTracing.ShouldBe(0);
        page.WaitForAssertion(() => page.Find("section[aria-labelledby='workflow-saga-heading']").TextContent.ShouldContain(WorkflowTraceScenario.Workflow, StringComparison.Ordinal));
        page.Markup.ShouldNotContain("Tracing workflow…", StringComparison.Ordinal);
        page.Find("button[type='submit']").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void Catalog_deliveries_say_they_are_loading_until_the_first_page_arrives()
    {
        // Arrange
        using var transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(EmptyPage, HttpStatusCode.OK));
        using var client = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        Services.AddSingleton(HeldApi.Create<IMessagingHealthApiClient>(new MessagingHealthApiClient(client), _gate.Task));

        // Act
        var page = Render<CatalogDelivery>();
        var statusWhileLoading = page.FindAll("[role='status']").Select(status => status.TextContent).ToArray();
        var requestsWhileLoading = transport.Requests.Count;
        _gate.SetResult();

        // Assert
        statusWhileLoading.ShouldContain("Loading Catalog deliveries…");
        requestsWhileLoading.ShouldBe(0);
        page.WaitForAssertion(() => page.Markup.ShouldNotContain("Loading Catalog deliveries…", StringComparison.Ordinal));
        transport.Requests.ShouldHaveSingleItem();
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Fact]
    public void Maintenance_history_says_it_is_loading_until_it_arrives()
    {
        // Arrange
        const string payload = """
            {
              "schedules": [{"job":"Drafts","isPaused":true,"fixedDelay":"1.00:00:00","nextDueAtUtc":"2026-01-05T08:00:00Z"}],
              "draftRuns": [{ "occurredAtUtc": "2026-01-05T00:00:00Z", "purgedCount": 2, "heldCount": 1, "outcome": "Succeeded" }],
              "auditRuns": [],
              "idempotencyRuns": []
            }
            """;
        using var transport = new TestHttpMessageHandler(HttpResponseFactory.Json(payload, HttpStatusCode.OK));
        using var client = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        Services.AddSingleton(HeldApi.Create<IDocumentMaintenanceApiClient>(new DocumentMaintenanceApiClient(client), _gate.Task));

        // Act
        var page = Render<DocumentMaintenance>();
        var statusWhileLoading = page.Find("[role='status']").TextContent;
        var schedulesWhileLoading = page.FindAll("nav [data-schedule-state]").Count;
        _gate.SetResult();

        // Assert
        statusWhileLoading.ShouldBe("Loading maintenance history…");
        schedulesWhileLoading.ShouldBe(0);
        page.WaitForAssertion(() => page.FindAll("nav [data-schedule-state]").Select(item => item.TextContent).ShouldBe(["Paused"]));
        page.Markup.ShouldNotContain("Loading maintenance history…", StringComparison.Ordinal);
    }
}
