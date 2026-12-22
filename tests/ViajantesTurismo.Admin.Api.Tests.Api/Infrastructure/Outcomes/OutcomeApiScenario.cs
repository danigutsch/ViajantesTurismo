using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Mediator;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Hosts the Admin API with every endpoint dispatching to a test sender instead of the application handlers, for one Admin session.</summary>
internal sealed class OutcomeApiScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;

    private OutcomeApiScenario(WebApplicationFactory<ApiMarker> factory, HttpClient client, AdminHypermediaQueryProbe? queries)
    {
        _factory = factory;
        Client = client;
        Reads = queries;
    }

    /// <summary>Gets the client signed in as an Admin.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Gets the probe that answers reads, or null when the host reads nothing.</summary>
    private AdminHypermediaQueryProbe? Reads
    {
        get;
    }

    /// <summary>Gets the tour, customer and booking the host reads.</summary>
    /// <exception cref="InvalidOperationException">The scenario was not created to read.</exception>
    public AdminHypermediaQueryProbe Queries => Reads ?? throw new InvalidOperationException("The scenario reads nothing.");

    /// <summary>Creates a host whose endpoints dispatch to <paramref name="sender" />.</summary>
    public static OutcomeApiScenario Dispatching(ISender sender)
    {
        var factory = AdminApiTestHost.Create(services => UseSender(services, sender));
        return new OutcomeApiScenario(factory, factory.CreateClientAs("Admin"), null);
    }

    /// <summary>Creates a host like <see cref="Dispatching" /> whose Admin session names the given subject, or none when it is null.</summary>
    public static OutcomeApiScenario DispatchingForSubject(ISender sender, string? subject)
    {
        var factory = AdminApiTestHost.Create(services =>
        {
            UseSender(services, sender);
            SubjectClaimRewriter.Apply(services, subject);
        });
        return new OutcomeApiScenario(factory, factory.CreateClientAs("Admin"), null);
    }

    /// <summary>Creates a host like <see cref="Dispatching" /> that reads tours, customers and bookings from a probe.</summary>
    public static OutcomeApiScenario DispatchingWithReads(ISender sender)
    {
        var queries = new AdminHypermediaQueryProbe(new FakeCustomerStore(), new FakeTourStore());
        var factory = AdminApiTestHost.Create(services =>
        {
            UseSender(services, sender);
            services.Replace(ServiceDescriptor.Singleton<IQueryService>(queries));
        });
        return new OutcomeApiScenario(factory, factory.CreateClientAs("Admin"), queries);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }

    private static void UseSender(IServiceCollection services, ISender sender)
    {
        services.RemoveAll<ISender>();
        services.AddSingleton(sender);
    }
}
