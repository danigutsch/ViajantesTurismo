using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>Covers how the export endpoint answers a refused export and one too large for a single file.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DispositionHistoryExportOutcomeTests
{
    [Theory]
    [InlineData(ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData(ResultStatus.Conflict, HttpStatusCode.Conflict)]
    public async Task A_refused_export_is_a_validation_problem_or_a_conflict_and_returns_no_file(ResultStatus outcome, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var sender = new FixedOutcomeSender(outcome);
        await using var host = OutcomeTestHost.Create(sender);
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.PostAsync(new Uri($"{DispositionHistoryApiScenario.Route}/export", UriKind.Relative), null, ct);

        // Assert
        response.StatusCode.ShouldBe(expected);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_export_larger_than_one_file_may_be_is_a_conflict_that_asks_for_a_later_start()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instant = new DateTimeOffset(2030, 1, 5, 12, 0, 0, TimeSpan.Zero);
        var oversized = new DocumentDispositionHistoryExportDto
        {
            Format = "synthetic",
            FormatVersion = 1,
            ExportedAt = instant,
            Since = instant,
            Watermark = new GetDocumentDispositionWatermarkDto
            {
                Id = Guid.CreateVersion7(),
                CompleteThrough = instant,
                RecordedBy = "owner",
                RecordedAt = instant
            },
            EntryCount = 0,
            ContentSha256 = new string('0', (int)ContractConstants.DispositionHistoryExportMaxFileBytes + 1),
            Entries = []
        };
        var sender = new ScriptedSender(_ => Result.Ok(oversized));
        await using var host = OutcomeTestHost.Create(sender);
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.PostAsync(new Uri($"{DispositionHistoryApiScenario.Route}/export", UriKind.Relative), null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        body.ShouldContain("export from a later start", StringComparison.Ordinal);
        response.Content.Headers.ContentDisposition.ShouldBeNull();
    }
}
