using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.EntityFrameworkCore;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Verifies that the AppHost applies and publishes the EF Core migrations of every context that owns a schema.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.AppHostArea)]
public sealed class DatabaseMigrationModelTests
{
    [Fact]
    public void Every_schema_owning_context_has_a_migrations_resource()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var owners = Directory.GetFiles(Path.Combine(root, "src"), "*ModelSnapshot.cs", SearchOption.AllDirectories)
            .Select(static path => (
                Project: Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)) ?? string.Empty),
                Context: Path.GetFileNameWithoutExtension(path)[..^"ModelSnapshot".Length]))
            .Select(static owner => $"{owner.Project}: {owner.Project}.{owner.Context}")
            .Order(StringComparer.Ordinal)
            .ToArray();
        var builder = AppHostTestBuilder.Create();

        // Act
        builder.AddProductResources(HostedProfile.Admin);
        var migrations = builder.Resources.OfType<EFMigrationResource>()
            .Select(static resource => $"{Path.GetFileNameWithoutExtension(resource.MigrationsProjectPath)}: {resource.DbContextTypeName}")
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        owners.ShouldNotBeEmpty();
        migrations.ShouldBe(owners);
    }

    [Fact]
    public void The_database_initializer_waits_for_every_migration()
    {
        // Arrange
        var builder = AppHostTestBuilder.Create();

        // Act
        builder.AddProductResources(HostedProfile.System);
        var initializer = AppHostTestBuilder.Project(builder, ResourceNames.DatabaseInitializer);
        var waits = initializer.Annotations.OfType<WaitAnnotation>()
            .Where(static wait => wait.WaitType == WaitType.WaitForCompletion && wait.Resource is EFMigrationResource)
            .Select(static wait => wait.Resource);

        // Assert
        waits.ShouldBeEquivalentTo([.. builder.Resources.OfType<EFMigrationResource>()]);
    }

    [Theory]
    [InlineData(ResourceNames.AdminMigrations, ResourceNames.AdminDatabase)]
    [InlineData(ResourceNames.CatalogMigrations, ResourceNames.CatalogDatabase)]
    [InlineData(ResourceNames.BrandingMigrations, ResourceNames.CatalogDatabase)]
    [InlineData(ResourceNames.SecurityMigrations, ResourceNames.SecurityDatabase)]
    public void Each_migration_waits_for_its_own_database(string migrationsName, string databaseName)
    {
        // Arrange
        var builder = AppHostTestBuilder.Create();

        // Act
        builder.AddProductResources(HostedProfile.System);
        var migrations = builder.Resources.OfType<EFMigrationResource>().ShouldHaveSingleItem(resource => resource.Name == migrationsName);

        // Assert
        var databases = migrations.Annotations.OfType<WaitAnnotation>()
            .Select(static wait => wait.Resource)
            .OfType<PostgresDatabaseResource>()
            .Select(static database => database.Name);
        databases.ShouldBe([databaseName]);
    }

    [Fact]
    public void Migration_tools_share_no_environment_callback_with_the_database_initializer()
    {
        // Arrange
        var builder = AppHostTestBuilder.Create();

        // Act
        builder.AddProductResources(HostedProfile.System);
        var sharing = builder.Resources
            .SelectMany(static resource => resource.Annotations.OfType<EnvironmentCallbackAnnotation>()
                .Distinct()
                .Select(callback => (Callback: callback, resource.Name)))
            .GroupBy(static use => use.Callback)
            .Where(static uses => uses.Count() > 1)
            .SelectMany(static uses => uses.Select(static use => use.Name))
            .Distinct(StringComparer.Ordinal);

        // Assert
        sharing.ShouldBeEmpty();
    }

    [Fact]
    public void The_published_manifest_lists_neither_migrations_nor_their_tools()
    {
        // Arrange
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
        {
            Args = ["--operation", "publish", "--publisher", "manifest"],
            ProjectDirectory = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src", "ViajantesTurismo.AppHost"),
        });

        // Act
        builder.AddProductResources(HostedProfile.Full);
        var resources = builder.Resources.Where(static resource => resource.Name.EndsWith("-migrations", StringComparison.Ordinal)).ToArray();
        var listed = resources.Where(static resource => !resource.IsExcludedFromPublish()).Select(static resource => resource.Name);

        // Assert
        resources.Length.ShouldBe(8);
        listed.ShouldBeEmpty();
    }
}
