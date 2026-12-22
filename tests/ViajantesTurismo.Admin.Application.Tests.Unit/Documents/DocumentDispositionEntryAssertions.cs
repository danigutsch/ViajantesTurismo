using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Assertions on the optional parts a disposition history entry does not carry.</summary>
internal static class DocumentDispositionEntryAssertions
{
    /// <summary>Asserts that the entry names no hold basis, purpose or authority.</summary>
    /// <param name="entry">The entry.</param>
    public static void ShouldNameNoHold(this DocumentDispositionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        entry.HoldBasis.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
        entry.AuthorityReference.ShouldBeNull();
    }

    /// <summary>Asserts that the entry names no idempotency entry.</summary>
    /// <param name="entry">The entry.</param>
    public static void ShouldNameNoIdempotencyEntry(this DocumentDispositionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        entry.IdempotencyScope.ShouldBeNull();
        entry.IdempotencyKey.ShouldBeNull();
    }

    /// <summary>Asserts that the entry names no release request and no active staff count.</summary>
    /// <param name="entry">The entry.</param>
    public static void ShouldNameNoReleaseRequest(this DocumentDispositionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        entry.ReleaseRequestId.ShouldBeNull();
        entry.ActiveStaffCount.ShouldBeNull();
    }
}
