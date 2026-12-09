using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>Covers the maintenance history read and the disposition history paths a real database is not needed for.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class OperationsReadOutcomeTests
{
    [Fact]
    public async Task The_maintenance_history_is_returned_as_the_query_read_it()
    {
        // Arrange
        var query = new FixedMaintenanceHistoryQuery(new DocumentMaintenanceHistoryDto([], [], [], []));
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentMaintenanceHistoryQuery>();
            services.AddSingleton<IDocumentMaintenanceHistoryQuery>(query);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri("/api/v1/operations/document-maintenance", UriKind.Relative), ct);
        var history = await response.Content.ReadFromJsonAsync<DocumentMaintenanceHistoryDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = history.ShouldNotBeNull();
        read.DraftRuns.ShouldBeEmpty();
        read.Schedules.ShouldBeEmpty();
        query.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task An_export_from_a_given_instant_leaves_out_the_history_before_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);

        // Act
        using var whole = await source.Export(DispositionHistoryApiScenario.Instant(occurredAt.AddMinutes(-1)), ct);
        var wholeExport = await whole.Content.ReadFromJsonAsync<DocumentDispositionHistoryExportDto>(ct);
        using var later = await source.Export(DispositionHistoryApiScenario.Instant(occurredAt.AddMinutes(1)), ct);
        var laterExport = await later.Content.ReadFromJsonAsync<DocumentDispositionHistoryExportDto>(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        whole.StatusCode.ShouldBe(HttpStatusCode.OK);
        later.StatusCode.ShouldBe(HttpStatusCode.OK);
        wholeExport.ShouldNotBeNull().Entries.Count.ShouldBe(2);
        laterExport.ShouldNotBeNull().Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_replay_that_ends_in_an_outcome_the_endpoint_does_not_map_is_a_server_error()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);
        var sender = new FixedOutcomeSender(ResultStatus.Forbidden);
        await using var restore = OutcomeTestHost.Create(sender);
        using var client = restore.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContractConstants.DispositionHistoryExportContentType);
        var backupPoint = Uri.EscapeDataString(DispositionHistoryApiScenario.Instant(occurredAt.AddMinutes(-30)));

        // Act
        using var response = await client.PostAsync(
            new Uri($"{DispositionHistoryApiScenario.Route}/replay?backupPoint={backupPoint}", UriKind.Relative), content, ct);

        // Assert
        exported.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        sender.Requests.ShouldHaveSingleItem();
    }
}
