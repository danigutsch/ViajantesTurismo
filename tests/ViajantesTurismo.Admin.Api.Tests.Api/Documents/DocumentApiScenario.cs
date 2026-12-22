using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SharedKernel.Idempotency;
using SharedKernel.Mediator;
using SharedKernel.Testing.Logging;
using SharedKernel.Testing.Metrics;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Hosts the Admin API over document doubles the test chooses, for one authenticated session.</summary>
internal sealed class DocumentApiScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;
    private readonly List<HttpClient> _otherClients = [];

    private DocumentApiScenario(WebApplicationFactory<ApiMarker> factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Gets the client signed in with the session's role, or with no credentials when the role is null.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Creates a host with the services <paramref name="configure" /> replaces, and a session holding only <paramref name="role" />.</summary>
    public static DocumentApiScenario Create(
        Action<IServiceCollection>? configure = null,
        string? role = "Admin",
        string? environment = null,
        Action<IDictionary<string, string?>>? configureConfiguration = null)
    {
        var factory = AdminApiTestHost.Create(configure, environment, configureConfiguration);
        return new DocumentApiScenario(factory, factory.CreateClientAs(role));
    }

    /// <summary>Creates a host that records its audits in <paramref name="auditStore" />, saves through <paramref name="unitOfWork" /> and logs to <paramref name="loggerProvider" />, for a session holding only <paramref name="role" />.</summary>
    public static DocumentApiScenario RecordingAuditsAndLogs(
        CapturingDocumentAuditStore auditStore,
        FakeUnitOfWork unitOfWork,
        RecordingLoggerProvider loggerProvider,
        string? role = "Admin") =>
        Create(
            services =>
            {
                services.RemoveAll<IDocumentAuditStore>();
                services.AddSingleton<IDocumentAuditStore>(auditStore);
                services.RemoveAll<IUnitOfWork>();
                services.AddSingleton<IUnitOfWork>(unitOfWork);
                services.AddLogging(logging => logging.AddProvider(loggerProvider));
            },
            role);

    /// <summary>
    /// Creates a host that reads only <paramref name="document" />, captures audits in <paramref name="audits" /> and
    /// dispatches commands to <paramref name="sender" /> when one is given. Downloads read from <paramref name="documentStore" />
    /// when one is given.
    /// </summary>
    public static DocumentApiScenario Reading(
        GetDocumentDto document,
        CapturingDocumentAuditStore audits,
        ISender? sender = null,
        IDocumentStore? documentStore = null) =>
        Create(services =>
        {
            if (sender is not null)
            {
                services.RemoveAll<ISender>();
                services.AddSingleton(sender);
            }

            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(document));
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(audits);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            if (documentStore is not null)
            {
                services.RemoveAll<IDocumentStore>();
                services.AddSingleton(documentStore);
            }
        });

    /// <summary>
    /// Creates a host whose document sources, store and query service are all missing and whose idempotency store is
    /// <paramref name="idempotencyStore" />. Audits go to <paramref name="audits" /> and writes to <paramref name="unitOfWork" />
    /// when they are given.
    /// </summary>
    public static DocumentApiScenario WithMissingDocuments(
        IIdempotencyStore idempotencyStore, CapturingDocumentAuditStore? audits = null, FakeUnitOfWork? unitOfWork = null) =>
        Create(services =>
        {
            var missingDocuments = new MissingDocumentServices();
            services.RemoveAll<IQueryService>();
            services.AddSingleton<IQueryService, MissingDocumentSourceQueries>();
            services.RemoveAll<IDocumentSourceQuery>();
            services.AddSingleton<IDocumentSourceQuery, MissingDocumentSourceQueries>();
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton(idempotencyStore);
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            if (audits is not null)
            {
                services.RemoveAll<IDocumentAuditStore>();
                services.AddSingleton<IDocumentAuditStore>(audits);
            }

            if (unitOfWork is not null)
            {
                services.RemoveAll<IUnitOfWork>();
                services.AddSingleton<IUnitOfWork>(unitOfWork);
            }
        });

    /// <summary>Creates a host that uses the given document command doubles.</summary>
    public static DocumentApiScenario WithCommandDoubles(
        IDocumentStore store, IDocumentQueryService query, IDocumentAuditStore audit, IUnitOfWork unitOfWork) =>
        Create(services => services.UseDocumentCommandDoubles(store, query, audit, unitOfWork));

    /// <summary>Gets the routed endpoints of the hosted Admin API.</summary>
    public IEnumerable<RouteEndpoint> Routes => AdminApiTestHost.ReadRoutes(_factory);

    /// <summary>Creates another client of the host, signed in with <paramref name="role" /> or with no credentials when null.</summary>
    public HttpClient ClientAs(string? role)
    {
        var client = _factory.CreateClientAs(role);
        _otherClients.Add(client);
        return client;
    }

    /// <summary>Records the measurements of the host's meter factory.</summary>
    public MeterCollector RecordMetrics() => AdminApiTestHost.RecordMetrics(_factory);

    /// <summary>Captures the traces of the host's requests and document operations.</summary>
    public DocumentPrivacyTelemetryCapture RecordTraces() => AdminApiTestHost.RecordDocumentTraces(_factory);

    /// <summary>Sends a fresh operation key with every later request of the session.</summary>
    public void UseOperationKey() =>
        Client.DefaultRequestHeaders.Add(ContractConstants.IdempotencyKeyHeaderName, Guid.CreateVersion7().ToString("N"));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        foreach (var client in _otherClients)
        {
            client.Dispose();
        }

        await _factory.DisposeAsync();
    }
}
