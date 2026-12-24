using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedKernel.AspNetCore;
using SharedKernel.Blazor;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.Web.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>
/// Hosts the real Management Web Razor components on a loopback Kestrel port with synthetic authentication and the
/// production security headers, so a browser can drive them against the API clients registered by the caller.
/// </summary>
internal sealed class ManagementWebBrowserHost : IAsyncDisposable
{
    private readonly WebApplication application;

    private ManagementWebBrowserHost(WebApplication application, Uri baseUri)
    {
        this.application = application;
        BaseUri = baseUri;
    }

    /// <summary>Gets the loopback address the host listens on.</summary>
    public Uri BaseUri
    {
        get;
    }

    /// <summary>Starts the payment pages with typed clients bound to the supplied Admin API.</summary>
    public static async Task<ManagementWebBrowserHost> StartWithPayments(HttpClient admin, CancellationToken ct)
    {
        var registrations = new ServiceCollection();
        registrations.AddSingleton<IBookingPaymentsApiClient>(new BookingPaymentsApiClient(admin));
        registrations.AddSingleton<IPaymentInstructionsApiClient>(new PaymentInstructionsApiClient(admin));
        registrations.AddSingleton<IPaymentAccountsApiClient>(new PaymentAccountsApiClient(admin));
        registrations.AddSingleton<IStaffDirectoryApiClient>(new StaffDirectoryApiClient(admin));
        return await Start(registrations, ct);
    }

    /// <summary>Starts the host with typed clients for the pages under test.</summary>
    public static async Task<ManagementWebBrowserHost> StartWithClients(
        CancellationToken ct,
        IBookingsApiClient? bookings = null,
        ICustomersApiClient? customers = null,
        IToursApiClient? tours = null,
        ICatalogToursApiClient? catalog = null,
        TimeProvider? clock = null)
    {
        var registrations = new ServiceCollection();
        if (bookings is not null)
        {
            registrations.AddSingleton(bookings);
        }

        if (customers is not null)
        {
            registrations.AddSingleton(customers);
        }

        if (tours is not null)
        {
            registrations.AddSingleton(tours);
        }

        if (catalog is not null)
        {
            registrations.AddSingleton(catalog);
        }

        if (clock is not null)
        {
            registrations.AddSingleton(clock);
        }

        return await Start(registrations, ct);
    }

    /// <summary>Starts the host with the given service registrations layered over the page infrastructure.</summary>
    public static async Task<ManagementWebBrowserHost> Start(IServiceCollection registrations, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(registrations);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(App).Assembly.GetName().Name,
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(AlwaysAuthenticatedHandler.SchemeName)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, AlwaysAuthenticatedHandler>(AlwaysAuthenticatedHandler.SchemeName, null);
        builder.Services.AddManagementAuthorization();
        builder.Services.AddAntiforgery();
        builder.Services.AddCspNonce();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddUiFailureReporting();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddScoped<CustomerCreationState>();
        foreach (var registration in registrations)
        {
            builder.Services.Add(registration);
        }

        var app = builder.Build();
        app.UseManagementWebSecurityHeaders();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapStaticAssets().AllowAnonymous();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode().RequireAuthorization();
        app.MapManagementWebEndpoints();

        await app.StartAsync(ct);
        var address = (app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>() ?? throw new InvalidOperationException("The server publishes no addresses.")).Addresses.Single();
        return new ManagementWebBrowserHost(app, new Uri(address));
    }

    /// <summary>Creates a client that requests the hosted pages as a browser does before its circuit starts.</summary>
    /// <param name="timeout">How long a request may take.</param>
    public HttpClient CreateBrowserClient(TimeSpan timeout) => new() { BaseAddress = BaseUri, Timeout = timeout };

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await application.DisposeAsync();
    }
}
