using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Requires that the Catalog model declares a list column as a collection, so a change of one element is tracked and no host logs a warning.</summary>
public sealed class CatalogCollectionColumnTests
{
    [Fact]
    public void The_model_maps_no_collection_as_a_scalar()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=model")
            .ConfigureWarnings(static warnings => warnings.Throw(CoreEventId.AccidentalScalarCollection))
            .Options;
        using var context = new CatalogDbContext(options);

        // Act
        var model = context.Model;

        // Assert
        model.GetEntityTypes().ShouldNotBeEmpty();
    }
}
