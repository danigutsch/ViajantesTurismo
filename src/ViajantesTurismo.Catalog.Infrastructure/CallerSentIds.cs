using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Infrastructure;

/// <summary>Recognizes a repeated create: the insert of a record whose caller-sent identifier is already stored.</summary>
internal static class CallerSentIds
{
    private static readonly Type[] Records = [typeof(PublicMediaImage), typeof(EditablePublicContent)];

    /// <summary>Returns whether the save failed on the primary key of a record whose identifier the caller sends.</summary>
    public static bool IsRepeatedCreate(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
            && exception.Entries.Any(entry => Records.Contains(entry.Metadata.ClrType)
                && string.Equals(entry.Metadata.FindPrimaryKey()?.GetName(), violation.ConstraintName, StringComparison.Ordinal));
    }
}
