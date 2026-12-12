using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Recognizes a repeated create: the insert of a record whose caller-sent identifier is already stored.</summary>
internal static class CallerSentIds
{
    /// <summary>The rule a repeated create violates.</summary>
    public const string Rule = "admin.caller-sent-id";

    private static readonly Type[] Records =
    [
        typeof(Tour),
        typeof(Booking),
        typeof(Customer),
        typeof(StaffMember),
        typeof(DocumentHoldReleaseRequest),
        typeof(SubjectRequestCase)
    ];

    /// <summary>Returns whether the save failed on the primary key of a record whose identifier the caller sends.</summary>
    public static bool IsRepeatedCreate(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
            && exception.Entries.Any(entry => Records.Contains(entry.Metadata.ClrType)
                && string.Equals(entry.Metadata.FindPrimaryKey()?.GetName(), violation.ConstraintName, StringComparison.Ordinal));
    }
}
