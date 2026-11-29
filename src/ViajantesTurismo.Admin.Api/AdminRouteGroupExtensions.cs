using SharedKernel.ApiVersioning;
using SharedKernel.ApiVersioning.AspNetCore;
using SharedKernel.HttpCaching.AspNetCore;

namespace ViajantesTurismo.Admin.Api;

/// <summary>
/// Provides the Admin API's canonical route-group mappings and OpenAPI document names.
/// </summary>
internal static class AdminRouteGroupExtensions
{
    private static readonly ApiVersionDefinition CurrentApiVersion = new(new ApiVersion(1));
    private const string ToursRoutePrefix = "tours";
    private const string ToursGroupName = "Tours";
    private const string CustomersRoutePrefix = "customers";
    private const string CustomersGroupName = "Customers";
    private const string BookingsRoutePrefix = "bookings";
    private const string BookingsGroupName = "Bookings";
    private const string PaymentAccountsRoutePrefix = "payment-accounts";
    private const string PaymentAccountsGroupName = "PaymentAccounts";
    private const string DocumentsRoutePrefix = "documents";
    private const string DocumentsGroupName = "Documents";
    private const string OperationsRoutePrefix = "operations";
    private const string OperationsGroupName = "Operations";
    private const string StaffRoutePrefix = "staff";
    private const string StaffGroupName = "Staff";
    private const string PrivacyRoutePrefix = "privacy";
    private const string PrivacyGroupName = "Privacy";

    /// <summary>
    /// Gets the OpenAPI document names used by the Admin API.
    /// </summary>
    public static IReadOnlyCollection<string> OpenApiDocumentNames
    {
        get;
    } =
    [
        PaymentAccountsRoutePrefix,
        ToursRoutePrefix,
        CustomersRoutePrefix,
        BookingsRoutePrefix,
        DocumentsRoutePrefix,
        CurrentApiVersion.OpenApiDocumentName
    ];

    /// <summary>
    /// Gets the Admin API's active HTTP contract versions.
    /// </summary>
    public static IReadOnlyCollection<ApiVersionDefinition> ApiVersions
    {
        get;
    } =
    [
        CurrentApiVersion
    ];

    /// <summary>
    /// Maps the tours route group with the correct OpenAPI metadata.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapToursGroup(this WebApplication app)
    {
        return app.MapRouteGroup(ToursRoutePrefix, ToursGroupName);
    }

    /// <summary>
    /// Maps the customers route group with the correct OpenAPI metadata.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapCustomersGroup(this WebApplication app)
    {
        return app.MapRouteGroup(CustomersRoutePrefix, CustomersGroupName);
    }

    /// <summary>
    /// Maps the customer import route group with the correct OpenAPI metadata.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapCustomerImportsGroup(this WebApplication app)
    {
        return app.MapRouteGroup($"{CustomersRoutePrefix}/import", CustomersGroupName);
    }

    /// <summary>
    /// Maps the bookings route group with the correct OpenAPI metadata.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapBookingsGroup(this WebApplication app)
    {
        return app.MapRouteGroup(BookingsRoutePrefix, BookingsGroupName);
    }

    /// <summary>
    /// Maps the generated-documents route group with the correct OpenAPI metadata.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapDocumentsGroup(this WebApplication app)
    {
        return app.MapRouteGroup(DocumentsRoutePrefix, DocumentsGroupName)
            .WithNoStoreResponses($"/api/{CurrentApiVersion.RouteSegment}/{DocumentsRoutePrefix}");
    }

    /// <summary>Maps operations routes with the specified read permission and no-store response metadata.</summary>
    /// <param name="app">The web application to configure.</param>
    /// <param name="readPermission">The named authorization policy for this operations scope.</param>
    /// <returns>The configured operations group.</returns>
    public static RouteGroupBuilder MapOperationsGroup(this WebApplication app, string readPermission) =>
        app.MapRouteGroup(OperationsRoutePrefix, OperationsGroupName)
            .RequireAuthorization(readPermission)
            .WithNoStoreResponses($"/api/{CurrentApiVersion.RouteSegment}/{OperationsRoutePrefix}");

    /// <summary>Maps the staff directory routes, all requiring the staff management permission, with no-store responses.</summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured staff group.</returns>
    public static RouteGroupBuilder MapStaffGroup(this WebApplication app) =>
        app.MapRouteGroup(StaffRoutePrefix, StaffGroupName)
            .RequireAuthorization(AdminAuthorization.StaffManage)
            .WithNoStoreResponses($"/api/{CurrentApiVersion.RouteSegment}/{StaffRoutePrefix}");

    /// <summary>Maps the data-subject request routes, all requiring the Admin-only privacy permission, with no-store responses.</summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured privacy group.</returns>
    public static RouteGroupBuilder MapPrivacyGroup(this WebApplication app) =>
        app.MapRouteGroup(PrivacyRoutePrefix, PrivacyGroupName)
            .RequireAuthorization(AdminAuthorization.PrivacySubjectRequest)
            .WithNoStoreResponses($"/api/{CurrentApiVersion.RouteSegment}/{PrivacyRoutePrefix}");

    /// <summary>
    /// Maps the API error documentation route group with the current API version prefix.
    /// </summary>
    /// <param name="app">The web application to configure.</param>
    /// <returns>The configured route group builder.</returns>
    public static RouteGroupBuilder MapErrorDocumentationGroup(this WebApplication app)
    {
        return app.MapRouteGroup("docs/errors", "Errors");
    }

    /// <summary>Maps protected account lifecycle routes with no-store responses.</summary>
    public static RouteGroupBuilder MapPaymentAccountsGroup(this WebApplication app) => app.MapRouteGroup(PaymentAccountsRoutePrefix, PaymentAccountsGroupName)
        .WithNoStoreResponses($"/api/{CurrentApiVersion.RouteSegment}/{PaymentAccountsRoutePrefix}");

    private static RouteGroupBuilder MapRouteGroup(this WebApplication app, string routePrefix, string groupName)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrWhiteSpace(routePrefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);

        return app.MapApiVersionGroup(CurrentApiVersion)
            .MapGroup($"/{routePrefix}")
            .WithGroupName(groupName)
            .WithTags(groupName);
    }
}
