using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using ViajantesTurismo.Management.Security;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.ManagementSecurity;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class ManagementSecurityDbContextFactoryTests
{
    [Fact]
    public void Creates_the_postgresql_security_context_with_the_expected_data_protection_table()
    {
        // Arrange
        var factory = new ManagementSecurityDbContextFactory();

        // Act
        using var context = factory.CreateDbContext([]);
        var entityType = context.Model.FindEntityType(typeof(DataProtectionKey));

        // Assert
        context.Database.ProviderName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        var dataProtectionKeyEntity = entityType ?? throw new InvalidOperationException("The Data Protection key entity is not mapped.");
        dataProtectionKeyEntity.FindAnnotation("Relational:Schema").ShouldNotBeNull().Value.ShouldBe(ManagementSecurityDefaults.SchemaName);
        dataProtectionKeyEntity.FindAnnotation("Relational:TableName").ShouldNotBeNull().Value.ShouldBe("data_protection_keys");
    }

    [Fact]
    public void Maps_the_ticket_cache_table_and_expiration_index()
    {
        // Arrange
        var factory = new ManagementSecurityDbContextFactory();

        // Act
        using var context = factory.CreateDbContext([]);
        var entityType = context.Model.GetEntityTypes().SingleOrDefault(
            entity => entity.FindAnnotation("Relational:TableName")?.Value?.Equals(ManagementSecurityDefaults.TicketTableName) == true);

        // Assert
        var ticketCacheEntity = entityType.ShouldNotBeNull();
        var expirationIndex = ticketCacheEntity.GetIndexes().SingleOrDefault(
            index => index.Properties.Count == 1 && index.Properties[0].Name == "ExpiresAtTime");
        var schema = ticketCacheEntity.FindAnnotation("Relational:Schema")?.Value as string;
        schema.ShouldNotBeNull().ShouldBe(ManagementSecurityDefaults.SchemaName);
        ticketCacheEntity.FindPrimaryKey().ShouldNotBeNull();
        expirationIndex.ShouldNotBeNull();
    }

    [Fact]
    public void Registers_security_persistence_without_an_unkeyed_npgsql_data_source()
    {
        // Arrange
        var hasUnkeyedDataSource = ManagementSecurityPersistenceRegistrationTestContext.HasUnkeyedNpgsqlDataSource();

        // Assert
        hasUnkeyedDataSource.ShouldBeFalse();
    }

    [Fact]
    public void Registered_security_context_keeps_sensitive_logging_disabled()
    {
        // Act
        var sensitiveLogging = ManagementSecurityPersistenceRegistrationTestContext.IsSensitiveDataLoggingEnabled();

        // Assert
        sensitiveLogging.ShouldBeFalse();
    }

    [Fact]
    public void Registered_security_context_never_replays_a_failed_unit_of_work()
    {
        // Act
        var retries = ManagementSecurityPersistenceRegistrationTestContext.RetriesOnFailure();

        // Assert
        retries.ShouldBeFalse();
    }
}
