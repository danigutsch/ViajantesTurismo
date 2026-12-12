using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Guards which services receive each database's connection string.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.AppHostArea)]
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class AppHostDatabaseReferenceTests
{
    [Fact]
    public void Catalog_API_receives_only_the_catalog_database_connection()
    {
        // Arrange
        var builder = DistributedApplication.CreateBuilder([]);

        // Act
        AppHostComposition.AddProductResources(builder, HostedProfile.Full);
        var catalogApi = builder.Resources.Where(resource => resource.Name == ResourceNames.CatalogApi).ShouldHaveSingleItem();
        var references = catalogApi.Annotations.OfType<ResourceRelationshipAnnotation>()
            .Where(relationship => relationship.Type == "Reference")
            .Select(relationship => relationship.Resource.Name)
            .ToArray();

        // Assert
        references.ShouldContain(ResourceNames.CatalogDatabase);
        references.ShouldNotContain(ResourceNames.AdminDatabase);
    }
}
