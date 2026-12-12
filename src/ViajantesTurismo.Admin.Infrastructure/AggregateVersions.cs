using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Raises the version of a versioned record when any part of it changes, so of two commands that read the same version only the first
/// to commit is stored.
/// </summary>
/// <remarks>
/// A tour consists of its own row, its bookings and their payment histories; a customer of its own row and its owned tables; a document
/// lineage of its own row, its revisions, their fields, their sealed artifacts and the reviews of payment instructions; the staff directory of
/// its members. The other versioned records have no parts.
/// </remarks>
internal static class AggregateVersions
{
    private const string Version = nameof(Tour.Version);

    private static readonly HashSet<Type> Roots =
    [
        typeof(Tour),
        typeof(Customer),
        typeof(PaymentAccountRow),
        typeof(DocumentLineage),
        typeof(StaffDirectory),
        typeof(SubjectRequestCase),
        typeof(DocumentHoldReleaseRequest),
        typeof(BrandingRecoveryRecord),
    ];

    private static readonly HashSet<Type> Parents =
        [typeof(Tour), typeof(Customer), typeof(Booking), typeof(DocumentLineage), typeof(DocumentDraft), typeof(StaffDirectory)];

    /// <summary>Raises the version of every tracked record that has an unsaved change in one of its parts.</summary>
    /// <param name="context">The write context that is about to save.</param>
    /// <exception cref="InvalidOperationException">A part changed while the record it belongs to is not tracked.</exception>
    public static void Raise(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var tracked = context.ChangeTracker.Entries().ToArray();
        var changed = tracked.Where(static entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && !IsOnlyRequired(entry)).ToArray();
        if (changed.Length == 0)
        {
            return;
        }

        var parents = tracked.Where(static entry => Parents.Contains(entry.Metadata.ClrType))
            .ToDictionary(static entry => (entry.Metadata.ClrType, Id(entry, "Id")));
        foreach (var part in changed)
        {
            if (FindRoot(part, parents) is { State: EntityState.Unchanged or EntityState.Modified } root)
            {
                var version = root.Property(Version);
                version.CurrentValue = (version.OriginalValue is long read ? read : 0) + 1;
            }
        }
    }

    /// <summary>Makes the next save fail when the record changed after it was read, without raising its version.</summary>
    /// <param name="root">The record a decision depends on and does not change.</param>
    public static void RequireUnchanged(EntityEntry root)
    {
        ArgumentNullException.ThrowIfNull(root);

        root.Property(Version).IsModified = true;
    }

    /// <summary>Returns whether the stored type is a versioned record, or a part of one that other records reference.</summary>
    public static bool IsVersioned(IReadOnlyTypeBase record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return Roots.Contains(record.ClrType) || Parents.Contains(record.ClrType);
    }

    private static bool IsOnlyRequired(EntityEntry entry) =>
        entry.State == EntityState.Modified && Roots.Contains(entry.Metadata.ClrType)
        && entry.Properties.All(static property => !property.IsModified || property.Metadata.Name == Version);

    /// <summary>Returns the type and the identifier of the record that the entry is a part of, or null when it belongs to no versioned record.</summary>
    private static (Type Type, Guid Id)? ParentOf(EntityEntry entry) => entry.Entity switch
    {
        Booking booking => (typeof(Tour), booking.TourId),
        PaymentHistoryRow history => (typeof(Booking), history.BookingId),
        DocumentDraft revision => (typeof(DocumentLineage), revision.DocumentLineageId),
        DocumentArtifactBody artifact => (typeof(DocumentDraft), artifact.DocumentId),
        PaymentAuditRow { TargetId: { } documentId } audit when PaymentInstructionStore.IsReview(audit) => (typeof(DocumentDraft), documentId),
        StaffMember => (typeof(StaffDirectory), StaffDirectory.DirectoryId),
        _ when entry.Metadata.FindOwnership() is { } ownership && Parents.Contains(ownership.PrincipalEntityType.ClrType) =>
            (ownership.PrincipalEntityType.ClrType, Id(entry, ownership.Properties[0].Name)),
        _ => null,
    };

    private static EntityEntry? FindRoot(EntityEntry part, Dictionary<(Type Type, Guid Id), EntityEntry> parents)
    {
        var current = part;
        while (ParentOf(current) is { } parent)
        {
            current = parents.GetValueOrDefault(parent) ?? throw new InvalidOperationException(
                $"A change of {part.Metadata.DisplayName()} needs its {parent.Type.Name} {parent.Id} loaded in the same context.");
        }

        return Roots.Contains(current.Metadata.ClrType) ? current : null;
    }

    private static Guid Id(EntityEntry entry, string property) =>
        entry.Property(property).CurrentValue is Guid id ? id : throw new InvalidOperationException($"{entry.Metadata.DisplayName()} has no identifier.");
}
