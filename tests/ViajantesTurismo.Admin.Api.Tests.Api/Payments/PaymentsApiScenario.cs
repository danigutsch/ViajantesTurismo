using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Testing.Metrics;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Hosts the Admin API with the payment workflow switched on or off, for one authenticated session.</summary>
internal sealed class PaymentsApiScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;

    private PaymentsApiScenario(WebApplicationFactory<ApiMarker> factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Gets the client signed in with the session's role.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>
    /// Creates a host whose one session holds only <paramref name="role" />. The payment workflow is enabled unless
    /// <paramref name="enabled" /> is false; <paramref name="configure" /> and <paramref name="configureConfiguration" />
    /// change the services and the configuration.
    /// </summary>
    public static PaymentsApiScenario Create(
        string role = "Admin",
        bool enabled = true,
        string? environment = null,
        Action<IServiceCollection>? configure = null,
        Action<IDictionary<string, string?>>? configureConfiguration = null)
    {
        var factory = AdminApiTestHost.Create(
            configure,
            environment,
            configuration =>
            {
                configuration["Payments:Enabled"] = enabled.ToString();
                configureConfiguration?.Invoke(configuration);
            });
        return new PaymentsApiScenario(factory, factory.CreateClientAs(role));
    }

    /// <summary>
    /// Creates a host whose payment stores are empty, whose commands go to <paramref name="sender" /> and whose account
    /// reads go to <paramref name="queries" />.
    /// </summary>
    public static PaymentsApiScenario WithFakes(
        PaymentEndpointSender sender,
        PaymentAccountQueryProbe queries,
        string role = "Admin",
        bool enabled = true,
        string? environment = null,
        Action<IServiceCollection>? configure = null,
        Action<IDictionary<string, string?>>? configureConfiguration = null) =>
        Create(
            role,
            enabled,
            environment,
            configure: services =>
            {
                PaymentEndpointServices.Configure(services, sender, queries);
                configure?.Invoke(services);
            },
            configureConfiguration: configureConfiguration);

    /// <summary>
    /// Creates a host like <see cref="WithFakes" /> that also holds one retained instruction, whose document is readable
    /// unless <paramref name="documentReadable" /> is false.
    /// </summary>
    public static PaymentsApiScenario WithRetainedInstruction(
        PaymentInstructionSnapshot snapshot, PaymentEndpointSender sender, bool documentReadable = true) =>
        WithFakes(
            sender,
            new PaymentAccountQueryProbe(),
            configure: services =>
            {
                services.RemoveAll<IPaymentInstructionStore>();
                services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
                services.RemoveAll<IDocumentQueryService>();
                services.AddSingleton<IDocumentQueryService>(documentReadable
                    ? new SingleDocumentQueryService(RetainedPaymentInstruction.Document(snapshot.DocumentId, snapshot.Terms.BookingId))
                    : new MissingDocumentServices());
            });

    /// <summary>Creates a host that answers payment account reads from <paramref name="queries" />.</summary>
    public static PaymentsApiScenario ReadingAccounts(PaymentAccountQueryProbe queries, string role, bool enabled) =>
        Create(role, enabled, configure: services =>
        {
            services.RemoveAll<IPaymentAccountQueryService>();
            services.AddSingleton<IPaymentAccountQueryService>(queries);
        });

    /// <summary>Creates a host that answers booking financial reads from <paramref name="queries" />.</summary>
    public static PaymentsApiScenario ReadingFinances(IPaymentFinancialQueryService queries, string role, bool enabled) =>
        Create(role, enabled, configure: services =>
        {
            services.RemoveAll<IPaymentFinancialQueryService>();
            services.AddSingleton(queries);
        });

    /// <summary>Sends a fresh operation key with every later request of the session.</summary>
    public void UseOperationKey()
    {
        Client.DefaultRequestHeaders.Add(ContractConstants.IdempotencyKeyHeaderName, Guid.CreateVersion7().ToString("N"));
    }

    /// <summary>Records the document operation measurements of the host.</summary>
    public MeterCollector RecordMetrics() => AdminApiTestHost.RecordMetrics(_factory);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
