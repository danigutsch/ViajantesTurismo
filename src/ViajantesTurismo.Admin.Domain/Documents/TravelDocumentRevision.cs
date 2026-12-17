using JetBrains.Annotations;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Records what a travel document knows about one revision beyond its content and lifecycle.</summary>
public sealed class TravelDocumentRevision
{
    private byte[]? _pendingArtifact;

    /// <summary>Records the facts of a generated revision.</summary>
    internal TravelDocumentRevision(Guid id, Guid documentId, TravelDocumentDraft draft, DocumentManualReviewReasons reviewReasons)
    {
        Id = id;
        DocumentId = documentId;
        BrandingSourceRevision = draft.BrandingSourceRevision;
        TravelerCustomerIds = [.. draft.TravelerCustomerIds];
        ManualReviewReasons = reviewReasons;
        RequiresManualReview = reviewReasons != DocumentManualReviewReasons.None;
    }

    [UsedImplicitly]
    private TravelDocumentRevision()
    {
    }

    /// <summary>Gets the identity shared with the revision of the document lineage.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the travel document that owns the revision.</summary>
    public Guid DocumentId
    {
        get; private init;
    }

    /// <summary>Gets the customers who travelled on the booking when the revision was generated.</summary>
    public IReadOnlyList<Guid> TravelerCustomerIds
    {
        get; private set;
    } = [];

    /// <summary>Gets the revision of the Branding event that supplied the captured branding.</summary>
    public long BrandingSourceRevision
    {
        get; private init;
    }

    /// <summary>Gets whether staff must acknowledge source or template changes before the revision can be approved.</summary>
    public bool RequiresManualReview
    {
        get; private set;
    }

    /// <summary>Gets what changed since the replaced revision.</summary>
    public DocumentManualReviewReasons ManualReviewReasons
    {
        get; private set;
    }

    /// <summary>Records that staff acknowledged the source or template changes.</summary>
    internal void AcknowledgeChanges() => RequiresManualReview = false;

    /// <summary>Undoes an acknowledgement that belonged to an approval which was then refused.</summary>
    internal void ReinstateManualReview() => RequiresManualReview = true;

    /// <summary>Keeps the bytes of the finalized artifact until persistence stores them.</summary>
    internal void KeepArtifact(byte[] content) => _pendingArtifact = (byte[])content.Clone();

    /// <summary>Returns a copy of the artifact bytes kept in this unit of work, or null.</summary>
    internal ReadOnlyMemory<byte>? CopyArtifactContent() => _pendingArtifact is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>((byte[])_pendingArtifact.Clone());

    /// <summary>Returns the sealed bytes that persistence has not stored yet, or null.</summary>
    internal PendingDocumentArtifact? PendingArtifact() => _pendingArtifact is null ? null : new PendingDocumentArtifact(Id, CopyArtifactContent()!.Value);

    /// <summary>Drops the kept bytes once persistence stored them.</summary>
    internal void ArtifactStored() => _pendingArtifact = null;
}
