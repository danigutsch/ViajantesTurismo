using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Hosts the Admin API over in-memory holds and staff and one known synthetic document, for one authenticated session.</summary>
internal sealed class DocumentHoldScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;

    private DocumentHoldScenario(
        WebApplicationFactory<ApiMarker> factory, HttpClient client, Guid documentId, InMemoryDispositionHoldStore holds)
    {
        _factory = factory;
        Client = client;
        DocumentId = documentId;
        Holds = holds;
    }

    /// <summary>Gets the client signed in with the session's role, or with no credentials when the role is null.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Gets the identifier of the one document that resolves to a lineage.</summary>
    public Guid DocumentId
    {
        get;
    }

    /// <summary>Gets the holds the hosted API places and releases.</summary>
    public InMemoryDispositionHoldStore Holds
    {
        get;
    }

    /// <summary>Gets the route of the holds of the document.</summary>
    public Uri HoldsRoute => new($"/api/v1/documents/{DocumentId}/holds", UriKind.Relative);

    /// <summary>Gets the route of one hold of the document, below the given action when one is named.</summary>
    public Uri HoldRoute(Guid holdId, string? action = null) =>
        new($"/api/v1/documents/{DocumentId}/holds/{holdId}{(action is null ? string.Empty : "/" + action)}", UriKind.Relative);

    /// <summary>
    /// Creates a host whose one session holds only <paramref name="role" /> (no credentials when null). The holds are
    /// empty and the staff directory is empty unless given; audits go to <paramref name="audits" /> when given.
    /// A <paramref name="shared" /> state lets several hosts work on the same release decisions.
    /// </summary>
    public static DocumentHoldScenario Create(
        string? role = "Admin",
        InMemoryDispositionHoldStore? holds = null,
        CapturingDocumentAuditStore? audits = null,
        InMemoryStaffDirectoryStore? staff = null,
        SharedHoldState? shared = null,
        Action<IServiceCollection>? configure = null)
    {
        var documentId = shared?.DocumentId ?? Guid.CreateVersion7();
        var heldBy = holds ?? shared?.Holds ?? new InMemoryDispositionHoldStore();
        var releases = shared?.Releases ?? new InMemoryDocumentHoldReleaseStore();
        var factory = AdminApiTestHost.Create(services =>
        {
            var query = new FakeDocumentHoldQuery(heldBy) { Releases = releases };
            query.LineageByDocument[documentId] = shared?.LineageId ?? Guid.CreateVersion7();
            services.RemoveAll<IDocumentHoldReleaseStore>();
            services.AddSingleton<IDocumentHoldReleaseStore>(releases);
            services.RemoveAll<IStaffDirectoryStore>();
            services.AddSingleton<IStaffDirectoryStore>(staff ?? new InMemoryStaffDirectoryStore());
            services.RemoveAll<IDocumentHoldQuery>();
            services.AddSingleton<IDocumentHoldQuery>(query);
            services.RemoveAll<IDispositionHoldStore>();
            services.AddSingleton<IDispositionHoldStore>(heldBy);
            if (audits is not null)
            {
                services.RemoveAll<IDocumentAuditStore>();
                services.AddSingleton<IDocumentAuditStore>(audits);
            }

            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            configure?.Invoke(services);
        });
        return new DocumentHoldScenario(factory, factory.CreateClientAs(role), documentId, heldBy);
    }

    /// <summary>Places a hold from the given body (a valid placement when none is given) and returns the hold's identifier.</summary>
    /// <exception cref="InvalidOperationException">The API did not answer 201 Created.</exception>
    public async Task<Guid> PlaceHold(CancellationToken ct, string body = DocumentHoldRequests.ValidPlacement)
    {
        using var content = DocumentHoldRequests.Json(body);
        using var response = await Client.PostAsync(HoldsRoute, content, ct);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Placing the hold answered {(int)response.StatusCode}.");
        }

        return Holds.Holds.Single().Id;
    }

    /// <summary>
    /// Requests the release of a hold. Whether it takes effect or waits for a second member depends on the staff
    /// directory of the host.
    /// </summary>
    /// <exception cref="InvalidOperationException">The API did not answer 200 OK.</exception>
    public async Task RequestRelease(Guid holdId, CancellationToken ct)
    {
        using var content = DocumentHoldRequests.Release();
        using var response = await Client.PostAsync(HoldRoute(holdId, "release"), content, ct);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException($"Requesting the release answered {(int)response.StatusCode}.");
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
