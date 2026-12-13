using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Preconditions;

/// <summary>Hosts the tour and customer routes with their real handlers and one stored record of each kind.</summary>
internal sealed class RecordPreconditionTestHost : IAsyncDisposable
{
    /// <summary>The route name of tours.</summary>
    public const string Tours = "tours";

    /// <summary>The route name of customers.</summary>
    public const string Customers = "customers";

    /// <summary>The name that every edit of this host sends.</summary>
    private const string EditedName = "Edited";

    private readonly Tour tour = EntityBuilders.BuildTour();
    private readonly Customer customer = EntityBuilders.BuildCustomer(options: null);
    private readonly WebApplicationFactory<ApiMarker> factory;
    private readonly HttpClient client;

    /// <summary>Creates the host.</summary>
    /// <param name="unitOfWork">The unit of work of every command.</param>
    public RecordPreconditionTestHost(IUnitOfWork unitOfWork)
    {
        var tours = new FakeTourStore();
        tours.AddExistingTour(tour);
        var customers = new FakeCustomerStore();
        customers.AddExistingCustomer(customer);
        factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<ITourStore>(_ => tours));
            services.Replace(ServiceDescriptor.Scoped<ICustomerStore>(_ => customers));
            services.Replace(ServiceDescriptor.Scoped(_ => unitOfWork));
            services.Replace(ServiceDescriptor.Scoped<IQueryService>(_ => new AdminHypermediaQueryProbe(customers, tours)));
        });
        client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
    }

    /// <summary>Returns whether an edit changed the record.</summary>
    /// <param name="record">The kind of the record.</param>
    public bool IsEdited(string record) => (record == Tours ? tour.Name : customer.PersonalInfo.FirstName) == EditedName;

    /// <summary>Reads the stored record.</summary>
    /// <param name="record">The kind of the record.</param>
    /// <param name="ct">Cancels the request.</param>
    public async Task<HttpResponseMessage> Read(string record, CancellationToken ct) => await client.GetAsync(Route(record), ct);

    /// <summary>Sends an edit of the stored record.</summary>
    /// <param name="record">The kind of the record.</param>
    /// <param name="ifMatch">The value of <c>If-Match</c>, or null to leave it out.</param>
    /// <param name="ct">Cancels the request.</param>
    public async Task<HttpResponseMessage> Edit(string record, string? ifMatch, CancellationToken ct) => record == Tours
        ? await client.PutIfMatch(Route(record), DtoBuilders.BuildUpdateTourDto(name: EditedName), ifMatch, ct)
        : await client.PutIfMatch(Route(record), DtoBuilders.BuildUpdateCustomerDto(firstName: EditedName), ifMatch, ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    private Uri Route(string record) => new($"/api/v1/{record}/{(record == Tours ? tour.Id : customer.Id)}", UriKind.Relative);
}
