using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Testing.AspNetCore;
using SharedKernel.Testing.Metrics;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Testing.Fakes;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Customers.Import;

/// <summary>
/// The Admin customer import endpoints on a real loopback Kestrel server, with a recording scanner, a fake customer
/// store and a probe that observes the request token and the body reads on the server side.
/// </summary>
internal sealed class CustomerImportKestrelScenario : IAsyncDisposable
{
    /// <summary>The import preview/apply route.</summary>
    public const string ImportRoute = "/api/v1/customers/import/";

    /// <summary>The import commit route.</summary>
    public const string CommitRoute = "/api/v1/customers/import/commit";

    /// <summary>A valid import CSV with one customer.</summary>
    public const string ValidCsv =
        "FirstName,LastName,Gender,BirthDate,Nationality,Occupation,NationalId,IdNationality," +
        "Email,Mobile,Street,Neighborhood,PostalCode,City,State,Country," +
        "WeightKg,HeightCentimeters,BikeType,RoomType,BedType,EmergencyContactName,EmergencyContactMobile\n" +
        "Ana,Silva,Male,1990-01-01,Brazilian,Engineer,A12345678,BR," +
        "ana@example.com,+5511999999999,Rua A,Centro,01000-000,Sao Paulo,SP,BR," +
        "75,175,Regular,DoubleOccupancy,SingleBed,Emergency Name,+5511888888888";

    private readonly WebApplicationFactory<ApiMarker> root;
    private readonly KestrelTestHost<ApiMarker> host;

    private CustomerImportKestrelScenario(
        WebApplicationFactory<ApiMarker> root,
        KestrelTestHost<ApiMarker> host,
        RequestLifetimeProbe probe,
        ChunkObservingScanProbe scanProbe,
        FakeCustomerStore store,
        FakeUnitOfWork unitOfWork)
    {
        this.root = root;
        this.host = host;
        BaseUri = host.BaseAddress;
        Probe = probe;
        ScanProbe = scanProbe;
        Store = store;
        UnitOfWork = unitOfWork;
        Client = new HttpClient { BaseAddress = host.BaseAddress, Timeout = TimeSpan.FromSeconds(60) };
        AdminApiTestHost.ConfigureAuthenticatedClient(Client, "Admin");
    }

    /// <summary>The loopback address of the server.</summary>
    public Uri BaseUri
    {
        get;
    }

    /// <summary>An authenticated client for the server.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Server-side observation of the import request.</summary>
    public RequestLifetimeProbe Probe
    {
        get;
    }

    /// <summary>Observes when each scan starts and records the bytes the scanner receives.</summary>
    public ChunkObservingScanProbe ScanProbe
    {
        get;
    }

    /// <summary>The customer store the import handler persists into.</summary>
    public FakeCustomerStore Store
    {
        get;
    }

    /// <summary>The unit of work the import handler commits through.</summary>
    public FakeUnitOfWork UnitOfWork
    {
        get;
    }

    /// <summary>Gets the Authorization header value of the client.</summary>
    public string Authorization => Client.DefaultRequestHeaders.Authorization!.ToString();

    /// <summary>Starts a recorder scoped to this server's metrics.</summary>
    public MeterCollector RecordMetrics() => MeterCollector.Attach(host.Services.GetRequiredService<IMeterFactory>());

    /// <summary>Starts the server; <paramref name="routeSuffix"/> selects the observed route.</summary>
    public static CustomerImportKestrelScenario Start(string routeSuffix, Action<IWebHostBuilder>? configureHost = null)
    {
        var probe = new RequestLifetimeProbe(routeSuffix);
        var scanProbe = new ChunkObservingScanProbe();
        var store = new FakeCustomerStore();
        var unitOfWork = new FakeUnitOfWork();
        var root = AdminApiTestHost.Create(services =>
        {
            RequestProbeStartupFilter.Register(services, probe);
            services.Replace(ServiceDescriptor.Singleton(scanProbe.Scanner));
            services.Replace(ServiceDescriptor.Singleton<ICustomerStore>(store));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(unitOfWork));
        });
        var factory = root.WithWebHostBuilder(builder => configureHost?.Invoke(builder));

        var host = KestrelTestHost.StartFromFactory(factory);
        return new CustomerImportKestrelScenario(root, host, probe, scanProbe, store, unitOfWork);
    }

    /// <summary>Starts the server with <paramref name="scanner"/> as the malware scanner; <paramref name="routeSuffix"/> selects the observed route.</summary>
    public static CustomerImportKestrelScenario Start(string routeSuffix, IMalwareScanner scanner) =>
        Start(routeSuffix, host => host.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton(scanner))));

    /// <summary>Builds the multipart form that uploads <paramref name="csv"/> as the file named <paramref name="fileName"/>.</summary>
    public static MultipartFormDataContent Upload(byte[] csv, string fileName = "customers.csv")
    {
        var form = new MultipartFormDataContent();
        form.Add(MultipartPayload.FilePart(csv, ContractConstants.CustomerImportTextCsvContentType), "file", fileName);
        return form;
    }

    /// <summary>Builds the multipart form for a CSV file, with the empty resolutions field the commit route accepts.</summary>
    public static async Task<MultipartPayload> Form(byte[] csv, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        using var file = MultipartPayload.FilePart(csv, ContractConstants.CustomerImportTextCsvContentType);
        form.Add(file, "file", "customers.csv");
        return await MultipartPayload.From(form, ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await host.DisposeAsync();
        await root.DisposeAsync();
    }
}
