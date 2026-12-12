using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Recognizes a save that failed because another command changed or removed an Admin record after it was read.</summary>
/// <remarks>A record that another command stored first violates a unique rule, which <see cref="AdminUniqueRules" /> maps.</remarks>
internal static class LostRaces
{
    private const string DefaultSchema = "public";

    // The records that SharedKernel stores in this context report their own conflicts to the SharedKernel code that saves them.
    private static readonly HashSet<System.Reflection.Assembly> Owners =
        [typeof(Tour).Assembly, typeof(IUnitOfWork).Assembly, typeof(LostRaces).Assembly];

    /// <summary>Returns whether a save failed because another command committed first.</summary>
    /// <param name="exception">The failed save.</param>
    /// <param name="model">The model of the context that saved.</param>
    /// <returns>
    /// <see langword="true" /> when a stored version is no longer the one that was read, or a referenced part of a versioned record is gone or
    /// still needed.
    /// </returns>
    public static bool IsLostRace(DbUpdateException exception, IModel model)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(model);

        return exception switch
        {
            DbUpdateConcurrencyException => exception.Entries.Any(static entry => Owners.Contains(entry.Metadata.ClrType.Assembly)),
            { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation } violation } =>
                FindForeignKeys(violation, model).Any(static key => AggregateVersions.IsVersioned(key.PrincipalEntityType)),
            _ => false,
        };
    }

    // The error names the constraint. The entries of the exception do not: a batch of statements can report another statement than the one
    // that failed.
    private static IEnumerable<IForeignKey> FindForeignKeys(PostgresException violation, IModel model) => model.GetEntityTypes()
        .Where(table => string.Equals(table.GetTableName(), violation.TableName, StringComparison.Ordinal)
            && string.Equals(table.GetSchema() ?? DefaultSchema, violation.SchemaName, StringComparison.Ordinal))
        .SelectMany(static table => table.GetForeignKeys())
        .Where(key => string.Equals(key.GetConstraintName(), violation.ConstraintName, StringComparison.Ordinal));
}
