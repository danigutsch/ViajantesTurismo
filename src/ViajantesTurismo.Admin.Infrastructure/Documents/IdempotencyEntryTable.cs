using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Locates the SharedKernel idempotency table in the Admin write model. SharedKernel keeps the entity type internal, so
/// the table and column names come from the model that maps it instead of from copied literals.
/// </summary>
internal static class IdempotencyEntryTable
{
    private const string EntityTypeName = "SharedKernel.Idempotency.EntityFrameworkCore.IdempotencyEntryEntity";

    /// <summary>Returns a delete of the entry whose scope is parameter <c>{0}</c> and whose key is parameter <c>{1}</c>.</summary>
    /// <param name="dbContext">The write context whose model maps the idempotency table.</param>
    /// <returns>The SQL with delimited identifiers and two positional parameters.</returns>
    /// <exception cref="InvalidOperationException">The model does not map the idempotency table.</exception>
    public static string DeleteByScopeAndKey(AdminWriteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var entityType = dbContext.Model.FindEntityType(EntityTypeName)
            ?? throw new InvalidOperationException("The Admin write model does not map the idempotency table.");
        var table = StoreObjectIdentifier.Table(
            entityType.GetTableName() ?? throw new InvalidOperationException("The idempotency table has no name."),
            entityType.GetSchema());
        var sql = dbContext.GetService<ISqlGenerationHelper>();
        return $"DELETE FROM {sql.DelimitIdentifier(table.Name, table.Schema)} "
            + $"WHERE {sql.DelimitIdentifier(Column(entityType, "Scope", table))} = {{0}} "
            + $"AND {sql.DelimitIdentifier(Column(entityType, "Key", table))} = {{1}}";
    }

    private static string Column(IEntityType entityType, string property, StoreObjectIdentifier table) =>
        entityType.FindProperty(property)?.GetColumnName(table)
        ?? throw new InvalidOperationException($"The idempotency table maps no {property} column.");
}
