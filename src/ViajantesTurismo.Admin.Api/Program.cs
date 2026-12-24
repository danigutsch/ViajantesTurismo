using Microsoft.AspNetCore.Authorization;
using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.AspNetCore.RateLimiting;
using SharedKernel.AspNetCore.Seo;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.MalwareScanning.ClamAv;
using SharedKernel.Mediator;
using SharedKernel.OpenApi;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Api.Bookings;
using ViajantesTurismo.Admin.Api.Customers;
using ViajantesTurismo.Admin.Api.Customers.Import;
using ViajantesTurismo.Admin.Api.Documents;
using ViajantesTurismo.Admin.Api.Payments;
using ViajantesTurismo.Admin.Api.Privacy;
using ViajantesTurismo.Admin.Api.Errors;
using ViajantesTurismo.Admin.Api.Operations;
using ViajantesTurismo.Admin.Api.Staff;
using ViajantesTurismo.Admin.Api.Tours;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Resources;
using SharedKernel.ServiceDefaults;
using ViajantesTurismo.ServiceDefaults;

var builder = WebApplication.CreateSlimBuilder(args);

builder.WebHost.UseKestrelHttpsConfiguration();
builder.WebHost.ConfigureApiRequestLimits();

builder.AddApplicationDefaults(ViajantesTurismoServiceDefaults.Configure).AddViajantesTurismoTelemetry();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CustomerImportTelemetry>();

builder.Services.AddProblemDetails();
builder.Services.AddUnhandledExceptionHandler();
builder.Services.AddAuthenticationEventTelemetry();
builder.Services.AddRateLimitEventTelemetry();
builder.AddConfiguredTrustedForwardedHeaders();
builder.RequireExplicitAllowedHosts();
builder.Services.AddAdminSecurityBaseline(builder.Configuration);
builder.Services.AddApiSecurity(
        builder.Configuration,
        builder.Environment,
        ApiAudienceNames.Admin,
        ViajantesTurismo.ServiceDefaults.Authorization.RolePermissionServiceCollectionExtensions.AddRolePermissions(
            builder.Services,
            builder.Configuration,
            AdminAuthorization.RolePermissionsSectionName,
            AdminAuthorization.PermissionsByRole))
    .AddPermissionPolicies(AdminAuthorization.AllPermissions)
    .AddActiveApproverPolicies();
builder.Services.AddScoped<IAuthorizationHandler, ActiveApproverHandler>();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default));

builder.Services.AddAdminOpenApiDocuments();
builder.Services.AddMultipartUploadTimeout(TimeSpan.FromMinutes(2));
builder.Services.AddConfiguredClamAvMalwareScanner(builder.Configuration, builder.Environment);

builder.AddApplication();
builder.Services.AddMediator();
builder.AddInfrastructure();
builder.Services.AddDispositionHistorySigning();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ViajantesTurismo.Admin.Contracts.Application.PaymentAccountContractJsonContext.Default));

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ViajantesTurismo.Admin.Contracts.Application.PaymentFinancialContractJsonContext.Default));

var maintenanceEnabled = builder.AddHttpMaintenanceReadiness();
var app = builder.Build();

app.UseForwardedHeaders();

app.UseExceptionHandler();

app.MapConfiguredOpenApi();

app.UseCors(AdminSecurityBaseline.CorsPolicyName);

app.UseNoStoreResponses();

app.UseApiSecurity();
app.UseHttpMaintenance(maintenanceEnabled, browser: false);
app.UseRateLimiter();
app.UseApiRequestTimeouts();

app.MapToursEndpoints();
app.MapCustomerEndpoints();
app.MapBookingEndpoints();
app.MapDocumentEndpoints();
app.MapDocumentMaintenanceEndpoints();
app.MapMessagingHealthEndpoints();
app.MapBrandingRecoveryEndpoints();
app.MapDispositionHistoryEndpoints();
app.MapMessagingControlEndpoints();
app.MapDocumentHoldEndpoints();
app.MapPaymentAccountEndpoints();
app.MapBookingFinancialEndpoints();
app.MapPaymentInstructionEndpoints();
app.MapStaffDirectoryEndpoints();
app.MapSubjectRequestEndpoints();
app.MapErrorDocumentationEndpoints();
app.MapRobotsTxt(ApiCrawlerPolicy.RobotsText);

app.MapHealthEndpoints();

await app.RunAsync();
