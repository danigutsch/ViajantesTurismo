using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Raises the version of a tour or a customer when any part of it changes, so of two commands that read the same version only the first
/// to commit is stored.
/// </summary>
/// <remarks>
/// A tour consists of its own row, its bookings and their payment histories; a customer consists of its own row and its owned tables.
/// </remarks>
internal static class AggregateVersions
{
    /// <summary>Raises the version of every tracked tour and customer that has an unsaved change in one of its parts.</summary>
    /// <param name="context">The write context that is about to save.</param>
    /// <exception cref="InvalidOperationException">A part changed while its tour or customer is not tracked.</exception>
    public static void Raise(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var tracked = context.ChangeTracker.Entries().ToArray();
        var changed = tracked.Where(static entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        if (changed.Length == 0)
        {
            return;
        }

        var parts = tracked.Where(static entry => entry.Entity is Tour or Customer or Booking)
            .ToDictionary(static entry => (entry.Metadata.ClrType, Id(entry, "Id")));
        foreach (var part in changed)
        {
            if (FindRoot(part, parts) is { State: EntityState.Unchanged or EntityState.Modified } root)
            {
                var version = root.Property(nameof(Tour.Version));
                version.CurrentValue = (version.OriginalValue is long read ? read : 0) + 1;
            }
        }
    }

    /// <summary>Returns whether a save failed because another command changed or removed the tour or the customer after it was read.</summary>
    /// <param name="exception">The failed save.</param>
    /// <returns><see langword="true" /> when a stored version or a stored part of the aggregate is no longer the one that was read.</returns>
    public static bool IsLostRace(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is DbUpdateConcurrencyException
            or { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation } }
            && exception.Entries.Any(static entry => ParentOf(entry) is not null || entry.Entity is Tour or Customer);
    }

    /// <summary>Returns the type and the identifier of the record that the entry is a part of, or null when it belongs to no tour or customer.</summary>
    private static (Type Type, Guid Id)? ParentOf(EntityEntry entry) => entry.Entity switch
    {
        Booking booking => (typeof(Tour), booking.TourId),
        PaymentHistoryRow history => (typeof(Booking), history.BookingId),
        _ when entry.Metadata.FindOwnership() is { } ownership
            && ownership.PrincipalEntityType.ClrType is var owner
            && (owner == typeof(Tour) || owner == typeof(Customer) || owner == typeof(Booking)) => (owner, Id(entry, ownership.Properties[0].Name)),
        _ => null,
    };

    private static EntityEntry? FindRoot(EntityEntry part, Dictionary<(Type Type, Guid Id), EntityEntry> parts)
    {
        var current = part;
        while (ParentOf(current) is { } parent)
        {
            current = parts.GetValueOrDefault(parent) ?? throw new InvalidOperationException(
                $"A change of {part.Metadata.DisplayName()} needs its {parent.Type.Name} {parent.Id} loaded in the same context.");
        }

        return current.Entity is Tour or Customer ? current : null;
    }

    private static Guid Id(EntityEntry entry, string property) =>
        entry.Property(property).CurrentValue is Guid id ? id : throw new InvalidOperationException($"{entry.Metadata.DisplayName()} has no identifier.");
}
