using Aspire.Hosting.Dotnet;
using Aspire.Hosting.EntityFrameworkCore;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost;

/// <summary>Adds the EF Core migrations of the application databases to the Aspire model.</summary>
internal static class DatabaseMigrationExtensions
{
    /// <summary>
    /// Adds the migrations of every context that owns a schema. Run mode applies them before
    /// <paramref name="initializer"/> starts; publishing writes one migration bundle and one idempotent SQL script for
    /// each of them.
    /// </summary>
    /// <param name="initializer">The database initializer, which is the EF Core startup project and references every migrations project.</param>
    /// <param name="adminDatabase">The Admin database resource.</param>
    /// <param name="catalogDatabase">The Catalog database resource, which also holds the Branding schema.</param>
    /// <param name="securityDatabase">The Management security database resource.</param>
    /// <returns>The database initializer, waiting for every migration.</returns>
    public static IResourceBuilder<DotnetProjectResource> WithDatabaseMigrations(
        this IResourceBuilder<DotnetProjectResource> initializer,
        IResourceBuilder<IResourceWithConnectionString> adminDatabase,
        IResourceBuilder<IResourceWithConnectionString> catalogDatabase,
        IResourceBuilder<IResourceWithConnectionString> securityDatabase)
    {
        var admin = initializer.AddMigrations(
            ResourceNames.AdminMigrations, "ViajantesTurismo.Admin.Infrastructure", "AdminWriteDbContext", adminDatabase);
        var catalog = initializer.AddMigrations(
            ResourceNames.CatalogMigrations, "ViajantesTurismo.Catalog.Infrastructure", "CatalogDbContext", catalogDatabase);
        var branding = initializer.AddMigrations(
            ResourceNames.BrandingMigrations, "ViajantesTurismo.Branding.Infrastructure", "BrandingDbContext", catalogDatabase);
        var security = initializer.AddMigrations(
            ResourceNames.SecurityMigrations, "ViajantesTurismo.Management.Security", "ManagementSecurityDbContext", securityDatabase);

        return initializer
            .WaitForCompletion(admin)
            .WaitForCompletion(catalog)
            .WaitForCompletion(branding)
            .WaitForCompletion(security);
    }

    private static IResourceBuilder<EFMigrationResource> AddMigrations(
        this IResourceBuilder<DotnetProjectResource> initializer,
        string name,
        string project,
        string context,
        IResourceBuilder<IResourceWithConnectionString> database)
    {
        var migrations = initializer.AddEFMigrations(name, $"{project}.{context}")
            .WithMigrationsProject($"../{project}/{project}.csproj")
            .WithReference(database)
            .WaitFor(database)
            .RunDatabaseUpdateOnStart()
            .PublishAsMigrationScript()
            .PublishAsMigrationBundle()
            .ExcludeFromManifest();
        initializer.Resource.IsolateEnvironmentCallbacks();

        // The bundle and the script are the deployment input. The tool resource that creates them is not deployed.
        var builder = initializer.ApplicationBuilder;
        var tool = builder.Resources.OfType<ExecutableResource>().Single(resource => resource.Name == $"ef-tool-{name}");
        builder.CreateResourceBuilder(tool).ExcludeFromManifest();
        return migrations;
    }

    /// <summary>
    /// Gives the initializer its own environment callbacks. <c>AddEFMigrations</c> puts the initializer's callback objects
    /// on the migration tool as well, and each object keeps its first result, so the initializer would start without the
    /// values that the tool evaluated first. Remove this once the referenced Aspire.Hosting.EntityFrameworkCore version no
    /// longer shares them.
    /// </summary>
    private static void IsolateEnvironmentCallbacks(this DotnetProjectResource initializer)
    {
        for (var index = 0; index < initializer.Annotations.Count; index++)
        {
            if (initializer.Annotations[index] is EnvironmentCallbackAnnotation shared)
            {
                initializer.Annotations[index] = new EnvironmentCallbackAnnotation(shared.Callback);
            }
        }
    }
}
