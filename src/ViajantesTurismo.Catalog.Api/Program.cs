using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.AspNetCore.RateLimiting;
using SharedKernel.AspNetCore.Seo;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.OpenApi;
using ViajantesTurismo.Branding.AspNetCore;
using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Catalog.Api.Media;
using ViajantesTurismo.Catalog.Api.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure;
using SharedKernel.ServiceDefaults;
using ViajantesTurismo.ServiceDefaults;
using ViajantesTurismo.ServiceDefaults.RateLimiting;
using ViajantesTurismo.Resources;

var builder = WebApplication.CreateSlimBuilder(args);

builder.WebHost.UseKestrelHttpsConfiguration();
builder.WebHost.ConfigureApiRequestLimits();
builder.AddApplicationDefaults(ViajantesTurismoServiceDefaults.Configure).AddViajantesTurismoTelemetry();
builder.AddConfiguredTrustedForwardedHeaders();
builder.RequireExplicitAllowedHosts();
builder.AddSharedRateLimitStore(ResourceNames.Cache);
builder.Services.AddUnhandledExceptionHandler();
builder.Services.AddAuthenticationEventTelemetry();
builder.Services.AddRateLimitEventTelemetry();
builder.Services.AddCatalogOpenApiDocuments();
builder.Services.AddMultipartUploadTimeout(TimeSpan.FromMinutes(2));
builder.Services.AddOutputCache();
builder.Services.AddSingleton<PublicContentCache>();
builder.Services.AddScoped<MediaImageEdits>();
builder.Services.AddCatalogSecurityBaseline(builder.Configuration);
builder.Services.AddCatalogAndBrandingApiSecurity(builder.Configuration, builder.Environment);
builder.AddCatalogInfrastructure();
builder.AddBrandingModule(addOutboxRelay: !OpenApiGenerationMode.IsEnabled(builder.Environment));

var maintenanceEnabled = builder.AddHttpMaintenanceReadiness();
var app = builder.Build();

app.UseForwardedHeaders();

app.UseExceptionHandler();

app.MapConfiguredOpenApi();

app.UsePublicContentCultureNormalization();
app.UseCors(CatalogSecurityBaseline.CorsPolicyName);
app.UseNoStoreResponses();

app.UseApiSecurity();
app.UseHttpMaintenance(maintenanceEnabled, browser: false);
app.UseRateLimiter();
app.UseApiRequestTimeouts();
app.UseOutputCache();
app.MapCatalogEndpoints();
app.MapBrandingModule();
app.MapRobotsTxt(ApiCrawlerPolicy.RobotsText);

app.MapHealthEndpoints();

await app.RunAsync();
