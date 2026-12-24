namespace ViajantesTurismo.Resources;

/// <summary>
/// Contains constant resource names used across the application.
/// </summary>
public static class ResourceNames
{
    /// <summary>
    /// The name of the cache resource.
    /// </summary>
    public const string Cache = "cache";

    /// <summary>
    /// The name of the ClamAV malware scanner resource.
    /// </summary>
    public const string ClamAv = "clamav";

    /// <summary>
    /// The name of the SeaweedFS S3-compatible object-storage resource.
    /// </summary>
    public const string SeaweedFs = "seaweedfs";


    /// <summary>
    /// The name of the database server resource.
    /// </summary>
    public const string DatabaseServer = "database-server";

    /// <summary>The name of the PostgreSQL server metrics username parameter.</summary>
    public const string PostgreSqlServerMetricsUsername = "postgresql-server-metrics-username";

    /// <summary>The name of the PostgreSQL server metrics password parameter.</summary>
    public const string PostgreSqlServerMetricsPassword = "postgresql-server-metrics-password";

    /// <summary>
    /// The name of the Admin database resource.
    /// </summary>
    public const string AdminDatabase = "admin-database";

    /// <summary>
    /// The name of the Catalog database resource.
    /// </summary>
    public const string CatalogDatabase = "catalog-database";

    /// <summary>
    /// The name of the Management Web security-state database.
    /// </summary>
    public const string SecurityDatabase = "security-database";

    /// <summary>
    /// The name of the local OIDC identity-provider resource.
    /// </summary>
    public const string IdentityProvider = "identity-provider";

    /// <summary>
    /// The name of the local OIDC bootstrap-admin password parameter.
    /// </summary>
    public const string IdentityProviderAdminPassword = "identity-provider-admin-password";
    /// <summary>
    /// The name of the local OIDC conformance-user password parameter.
    /// </summary>
    public const string IdentityProviderConformanceUserPassword = "identity-provider-conformance-user-password";

    /// <summary>
    /// The name of the local OIDC Operator conformance-user password parameter.
    /// </summary>
    public const string IdentityProviderOperatorConformanceUserPassword = "identity-provider-operator-conformance-user-password";

    /// <summary>
    /// The name of the local OIDC k6 service-account client-secret parameter.
    /// </summary>
    public const string IdentityProviderK6ClientSecret = "identity-provider-k6-client-secret";

    /// <summary>
    /// The name of the Management Web OIDC client-secret parameter.
    /// </summary>
    public const string ManagementWebClientSecret = "management-web-client-secret";

    /// <summary>
    /// The name of the API service resource.
    /// </summary>
    public const string Api = "api";

    /// <summary>
    /// The name of the Catalog API service resource.
    /// </summary>
    public const string CatalogApi = "catalog-api";

    /// <summary>
    /// The name of the Catalog-owned integration-event worker resource.
    /// </summary>
    public const string CatalogIntegrationEventWorker = "catalog-integration-event-worker";

    /// <summary>
    /// The name of the Admin-owned integration-event worker resource.
    /// </summary>
    public const string AdminIntegrationEventWorker = "admin-integration-event-worker";

    /// <summary>
    /// The name of the web application resource.
    /// </summary>
    public const string WebApp = "web-app";

    /// <summary>
    /// The name of the public web application resource.
    /// </summary>
    public const string PublicWebApp = "public-web-app";

    /// <summary>
    /// The name of the self-hosted Umami web analytics resource, and of the connection string that Public Web reads its
    /// Umami website from.
    /// </summary>
    public const string Umami = "umami";

    /// <summary>
    /// The name of the public site's website resource in Umami.
    /// </summary>
    public const string UmamiPublicWebsite = "umami-public-website";

    /// <summary>
    /// The name of the one-shot database initializer resource, which is also the startup project of the EF Core migrations.
    /// </summary>
    public const string DatabaseInitializer = "database-initializer";

    /// <summary>The name of the Admin migrations resource and of its bundle and script.</summary>
    public const string AdminMigrations = "admin-migrations";

    /// <summary>The name of the Catalog migrations resource and of its bundle and script.</summary>
    public const string CatalogMigrations = "catalog-migrations";

    /// <summary>The name of the Branding migrations resource and of its bundle and script.</summary>
    public const string BrandingMigrations = "branding-migrations";

    /// <summary>The name of the Management security migrations resource and of its bundle and script.</summary>
    public const string SecurityMigrations = "security-migrations";

    /// <summary>
    /// The name of the PostgreSQL database observability service resource.
    /// </summary>
    public const string DatabaseObservability = "database-observability";

    /// <summary>
    /// The name of the Admin performance smoke test resource.
    /// </summary>
    public const string AdminPerformanceSmoke = "admin-performance-smoke";

    /// <summary>The name of the secret parameter that holds the Admin index-health connection string.</summary>
    public const string AdminIndexHealthConnectionStringParameter = "admin-index-health-connection-string";

    /// <summary>The name of the secret parameter that holds the Catalog index-health connection string.</summary>
    public const string CatalogIndexHealthConnectionStringParameter = "catalog-index-health-connection-string";
}
