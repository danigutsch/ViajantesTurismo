using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.MalwareScanning;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>
/// Hosts the Admin API over an in-memory disposition history, a counting replay target and a capturing audit store, for
/// one authenticated session. Two scenarios stand for the database of record and its restore.
/// </summary>
internal sealed class DispositionHistoryApiScenario : IAsyncDisposable
{
    /// <summary>The route prefix of the disposition history operations.</summary>
    public const string Route = "/api/v1/operations/disposition-history";

    private readonly WebApplicationFactory<AdminApiHostEntryPoint> factory;
    private readonly HttpClient client;

    private DispositionHistoryApiScenario(WebApplicationFactory<AdminApiHostEntryPoint> factory, HttpClient client)
    {
        this.factory = factory;
        this.client = client;
    }

    /// <summary>Gets the hosted Admin API.</summary>
    public WebApplicationFactory<AdminApiHostEntryPoint> Factory => factory;

    /// <summary>Gets the subject the test authentication assigns to the session.</summary>
    public static string Subject => "test-user";

    /// <summary>Gets the disposition history of the hosted database.</summary>
    public FakeDocumentDispositionHistoryStore History { get; } = new();

    /// <summary>Gets the replay operations the hosted database received.</summary>
    public CountingDocumentReplayTarget Target { get; } = new();

    /// <summary>Gets the document audit records the host wrote.</summary>
    public CapturingDocumentAuditStore Audits { get; } = new();

    /// <summary>
    /// Creates a host whose one session holds only <paramref name="role" />. A given scanner replaces the disabled one, and
    /// <paramref name="configure" /> changes the configuration, for example the signing keys.
    /// </summary>
    public static DispositionHistoryApiScenario Create(
        string role = "Admin", IMalwareScanner? scanner = null, Action<IDictionary<string, string?>>? configure = null)
    {
        DispositionHistoryApiScenario? scenario = null;
        var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentDispositionHistoryStore>();
            services.AddSingleton<IDocumentDispositionHistoryStore>(_ => scenario!.History);
            services.RemoveAll<IDocumentRestoreReplayTarget>();
            services.AddSingleton<IDocumentRestoreReplayTarget>(_ => scenario!.Target);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(_ => scenario!.Audits);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            if (scanner is not null)
            {
                services.RemoveAll<IMalwareScanner>();
                services.AddSingleton(scanner);
            }
        }, configureConfiguration: configure);
        var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        scenario = new DispositionHistoryApiScenario(factory, client);
        return scenario;
    }

    /// <summary>Seeds one purged audit record and one placed hold two hours ago, and returns the instant they occurred.</summary>
    public DateTimeOffset SeedHistory()
    {
        var occurredAt = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddHours(-2).ToUnixTimeSeconds());
        var lineageId = Guid.CreateVersion7();
        History.Add(DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), lineageId, occurredAt).Value);
        History.Add(DocumentDispositionEntry.HoldPlaced(new DocumentHoldPlacement(
            Guid.CreateVersion7(), lineageId, "LegalClaim", "purpose.claim-001", "authority:case-0001", "actor-0001", occurredAt, occurredAt, occurredAt.AddDays(90), null)).Value);
        return occurredAt;
    }

    /// <summary>Posts a watermark at <paramref name="completeThrough" />.</summary>
    public async Task<HttpResponseMessage> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct) =>
        await client.PostAsJsonAsync(
            new Uri($"{Route}/watermarks", UriKind.Relative),
            new CreateDocumentDispositionWatermarkDto
            {
                CompleteThrough = completeThrough,
            },
            ct);

    /// <summary>Requests an export, from <paramref name="since" /> when given as the raw query value.</summary>
    public async Task<HttpResponseMessage> Export(string? since, CancellationToken ct) =>
        await client.PostAsync(new Uri(since is null ? $"{Route}/export" : $"{Route}/export?since={Uri.EscapeDataString(since)}", UriKind.Relative), null, ct);

    /// <summary>Uploads a file for replay with the backup point as the raw query value, or without one.</summary>
    public async Task<HttpResponseMessage> Replay(string? backupPoint, byte[] file, string contentType, CancellationToken ct)
    {
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        var path = backupPoint is null ? $"{Route}/replay" : $"{Route}/replay?backupPoint={Uri.EscapeDataString(backupPoint)}";
        return await client.PostAsync(new Uri(path, UriKind.Relative), content, ct);
    }

    /// <summary>Uploads a JSON file for replay into a restore taken at <paramref name="backupPoint" />.</summary>
    public async Task<HttpResponseMessage> Replay(DateTimeOffset backupPoint, byte[] file, CancellationToken ct) =>
        await Replay(Instant(backupPoint), file, ContractConstants.DispositionHistoryExportContentType, ct);

    /// <summary>Sends a prepared request as the session.</summary>
    public async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken ct) => await client.SendAsync(request, ct);

    /// <summary>The identifier of a second synthetic signing key.</summary>
    public const string OtherKeyId = "test-2026-12";

    /// <summary>The material of a second synthetic signing key.</summary>
    public static readonly string OtherKey = Convert.ToBase64String("other-test-only-disposition-history-key"u8);

    /// <summary>
    /// Replaces one identifier in an export file and restates the entry count and the content hash, as someone who can
    /// write the file but does not hold the signing key could. The authentication tag is left as it was.
    /// </summary>
    public static byte[] Forge(byte[] file, Guid replaced, Guid replacement)
    {
        var text = Encoding.UTF8.GetString(file).Replace(replaced.ToString(), replacement.ToString(), StringComparison.Ordinal);
        var changed = JsonSerializer.Deserialize<DocumentDispositionHistoryExportDto>(text, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("The export file did not parse.");
        var export = DocumentDispositionHistoryExportMapper.MapToExport(changed)
            ?? throw new InvalidOperationException("The export file is incomplete.");
        var forged = export with
        {
            ContentSha256 = export.ComputeContentSha256(),
        };
        return JsonSerializer.SerializeToUtf8Bytes(DocumentDispositionHistoryExportMapper.MapToDto(forged), JsonSerializerOptions.Web);
    }

    /// <summary>Formats an instant as the round-trip text the endpoints take.</summary>
    public static string Instant(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }
}
