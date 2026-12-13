using SharedKernel.Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class AdminSchemaSqlTests
{
    [Fact]
    public void The_migration_creates_the_scheduler_tables_the_provider_defines()
    {
        // Arrange
        var schema = DocumentMaintenanceSchedule.DurableSchema;

        // Act
        var provider = PostgreSqlJobScheduler.CreateSchemaSql(schema);

        // Assert
        AdminSchemaSql.DocumentMaintenanceScheduler.ShouldBe(provider);
    }
}
