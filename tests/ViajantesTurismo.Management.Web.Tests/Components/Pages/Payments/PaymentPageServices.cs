namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>The services and signed-in user that the payment pages need.</summary>
internal static class PaymentPageServices
{
    /// <summary>Registers the scenario and the payment API clients, which send to the chosen transport.</summary>
    public static void AddPaymentPageClients(this BunitContext context, Func<IServiceProvider, HttpMessageHandler> transport)
    {
        context.Services.AddSingleton<PaymentPageHttpScenario>();
        context.Services.AddSingleton(provider => new HttpClient(transport(provider), disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        context.Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        context.Services.AddSingleton<IPaymentAccountsApiClient>(provider => new PaymentAccountsApiClient(provider.GetRequiredService<HttpClient>()));
        context.Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        context.Services.AddSingleton<IPaymentInstructionsApiClient>(provider => new PaymentInstructionsApiClient(provider.GetRequiredService<HttpClient>()));
        context.Services.AddSingleton(TimeProvider.System);
    }

    /// <summary>Registers the scenario and the payment API clients over the scenario transport.</summary>
    public static void AddPaymentPageClients(this BunitContext context) =>
        context.AddPaymentPageClients(provider => provider.GetRequiredService<PaymentPageHttpScenario>().Transport);

    /// <summary>Registers the clients over a gate that can hold the response of a read.</summary>
    public static void AddGatedPaymentPageClients(this BunitContext context)
    {
        context.Services.AddSingleton(provider => new PaymentProjectionResponseGate(provider.GetRequiredService<PaymentPageHttpScenario>().Transport));
        context.AddPaymentPageClients(provider => provider.GetRequiredService<PaymentProjectionResponseGate>());
    }

    /// <summary>Registers a booking with paged financial history and a staff directory stub.</summary>
    public static void AddBookingFinancialPaging(this BunitContext context, IBookingsApiClient bookings)
    {
        context.Services.AddSingleton(bookings);
        context.Services.AddSingleton<BookingFinancialPagingScenario>();
        context.Services.AddSingleton(services => new HttpClient(services.GetRequiredService<BookingFinancialPagingScenario>().Transport, disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        context.Services.AddSingleton<IBookingPaymentsApiClient>(services => new BookingPaymentsApiClient(services.GetRequiredService<HttpClient>()));
        context.Services.AddSingleton<StaffDirectoryStub>();
        context.Services.AddSingleton(services => services.GetRequiredService<StaffDirectoryStub>().Client);
        context.Services.AddSingleton(TimeProvider.System);
    }

    /// <summary>Signs in the administrator who owns the payment pages.</summary>
    public static BunitAuthorizationContext SignInAsPaymentAdmin(this BunitContext context)
    {
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
        return authorization;
    }
}
