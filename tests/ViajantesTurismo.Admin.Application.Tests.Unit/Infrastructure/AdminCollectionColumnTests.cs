using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Requires that the Admin models declare a list column as a collection, so a change of one element is tracked and no host logs a warning.</summary>
public sealed class AdminCollectionColumnTests
{
    [Fact]
    public void The_write_model_maps_no_collection_as_a_scalar()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql("Host=localhost;Database=model")
            .ConfigureWarnings(static warnings => warnings.Throw(CoreEventId.AccidentalScalarCollection))
            .Options;
        using var context = new AdminWriteDbContext(options);

        // Act
        var model = context.Model;

        // Assert
        model.GetEntityTypes().ShouldNotBeEmpty();
    }

    [Fact]
    public void The_read_model_maps_no_collection_as_a_scalar()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AdminReadDbContext>()
            .UseNpgsql("Host=localhost;Database=model")
            .ConfigureWarnings(static warnings => warnings.Throw(CoreEventId.AccidentalScalarCollection))
            .Options;
        using var context = new AdminReadDbContext(options);

        // Act
        var model = context.Model;

        // Assert
        model.GetEntityTypes().ShouldNotBeEmpty();
    }
}
