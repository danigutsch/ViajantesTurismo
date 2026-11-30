using JetBrains.Annotations;
using SharedKernel.Domain;
using SharedKernel.InputNormalization;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Represents a versioned, reviewable generated travel document revision.
/// </summary>
public sealed class DocumentDraft : IEntity<Guid>
{
    private const string HtmlArtifactContentType = "text/html; charset=utf-8";
    private const string ArtifactRetentionPolicyId = "DOC-RET-1.0";

    private readonly List<DocumentField> _fields = [];
    private bool _hasFinalizedArtifact;
    private DocumentArtifactBody? _finalizedArtifact;

    private DocumentDraft(
        Guid? bookingId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        int revision,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText,
        long brandingSourceRevision,
        DateTime createdAt,
        Guid? replacesDocumentId = null,
        Guid? documentLineageId = null)
    {
        Id = Guid.CreateVersion7();
        DocumentLineageId = documentLineageId ?? Guid.CreateVersion7();
        BookingId = bookingId;
        Type = type;
        Audience = audience;
        TemplateId = templateId;
        TemplateVersion = templateVersion;
        Revision = revision;
        SourceVersion = sourceVersion;
        _fields.AddRange(fields);
        BrandingVersion = brandingVersion;
        BrandingSourceRevision = brandingSourceRevision;
        BrandingName = brandingName;
        BrandingLogoUri = brandingLogoUri;
        BrandingPrimaryColor = brandingPrimaryColor;
        BrandingAccentColor = brandingAccentColor;
        BrandingBackgroundColor = brandingBackgroundColor;
        BrandingTextColor = brandingTextColor;
        BrandingHeadingFontFamily = brandingHeadingFontFamily;
        BrandingBodyFontFamily = brandingBodyFontFamily;
        BrandingFooterText = brandingFooterText;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RetentionExpiresAt = createdAt.AddDays(DocumentLimits.DraftRetentionDays);
        ReplacesDocumentId = replacesDocumentId;
    }

    /// <summary>
    /// DO NOT USE. This constructor is required by Entity Framework Core for materialisation.
    /// </summary>
    [UsedImplicitly]
    private DocumentDraft()
    {
    }

    /// <summary>Gets the opaque document revision identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the owning document lineage identifier.</summary>
    public Guid DocumentLineageId
    {
        get; private set;
    }

    /// <summary>Gets the source booking identifier, or <see langword="null"/> for a document that belongs to a tour.</summary>
    public Guid? BookingId
    {
        get; private init;
    }

    /// <summary>Gets the source tour identifier of a tour document, or <see langword="null"/> for a booking document.</summary>
    public Guid? TourId
    {
        get; private init;
    }

    /// <summary>
    /// Gets the customers who were the travelers of the source booking when this revision was generated. A subject request
    /// reaches the revision through this list after a traveler leaves the booking. A tour document records none.
    /// </summary>
    public IReadOnlyList<Guid> TravelerCustomerIds
    {
        get; private set;
    } = [];

    /// <summary>Gets the document type.</summary>
    public DocumentType Type
    {
        get; private init;
    }

    /// <summary>Gets the intended document audience.</summary>
    public DocumentAudience Audience
    {
        get; private init;
    }

    /// <summary>Gets the deployed template identifier.</summary>
    public string TemplateId { get; private init; } = default!;

    /// <summary>Gets the deployed template version.</summary>
    public string TemplateVersion { get; private init; } = default!;

    /// <summary>Gets the revision number within the document lineage.</summary>
    public int Revision
    {
        get; private init;
    }

    /// <summary>Gets the deterministic source-data version signal.</summary>
    public string SourceVersion { get; private init; } = default!;

    /// <summary>Gets the current workflow status.</summary>
    public DocumentStatus Status { get; private set; } = DocumentStatus.DraftGenerated;

    /// <summary>Gets the immutable captured branding version.</summary>
    public string BrandingVersion { get; private init; } = default!;

    /// <summary>Gets the positive Branding source revision of the captured snapshot.</summary>
    public long BrandingSourceRevision
    {
        get; private init;
    }

    /// <summary>Gets the immutable captured branding display name.</summary>
    public string BrandingName { get; private init; } = default!;

    /// <summary>Gets the immutable captured branding logo URI.</summary>
    public Uri? BrandingLogoUri
    {
        get; private init;
    }

    /// <summary>Gets the immutable captured primary brand color.</summary>
    public string BrandingPrimaryColor { get; private init; } = default!;

    /// <summary>Gets the immutable captured accent brand color.</summary>
    public string BrandingAccentColor { get; private init; } = default!;

    /// <summary>Gets the immutable captured document background color.</summary>
    public string BrandingBackgroundColor { get; private init; } = default!;

    /// <summary>Gets the immutable captured document text color.</summary>
    public string BrandingTextColor { get; private init; } = default!;

    /// <summary>Gets the immutable captured heading font family.</summary>
    public string BrandingHeadingFontFamily { get; private init; } = default!;

    /// <summary>Gets the immutable captured body font family.</summary>
    public string BrandingBodyFontFamily { get; private init; } = default!;

    /// <summary>Gets the immutable captured footer text.</summary>
    public string BrandingFooterText { get; private init; } = default!;

    /// <summary>Gets the classified document fields.</summary>
    public IReadOnlyList<DocumentField> Fields => _fields.AsReadOnly();

    /// <summary>Gets when this revision was created.</summary>
    public DateTime CreatedAt
    {
        get; private init;
    }

    /// <summary>Gets when this revision was last changed.</summary>
    public DateTime UpdatedAt
    {
        get; private set;
    }

    /// <summary>Gets when this revision may be removed under retention policy.</summary>
    public DateTime? RetentionExpiresAt
    {
        get; private set;
    }

    /// <summary>Gets when this revision was finalized.</summary>
    public DateTime? FinalizedAt
    {
        get; private set;
    }

    /// <summary>Gets the opaque finalized artifact name.</summary>
    public string? FinalizedArtifactName
    {
        get; private set;
    }

    /// <summary>Gets the sealed artifact's byte length recorded at finalization.</summary>
    internal int? FinalizedArtifactLength
    {
        get; private set;
    }

    /// <summary>Gets the sealed artifact's SHA-256 digest recorded at finalization.</summary>
    internal string? FinalizedArtifactSha256
    {
        get; private set;
    }

    /// <summary>Gets the delivered representation's media type recorded at finalization.</summary>
    internal string? FinalizedArtifactContentType
    {
        get; private set;
    }

    /// <summary>Gets the recorded renderer build identities, or null when the stored revision predates recording.</summary>
    internal string? FinalizedArtifactRendererVersion
    {
        get; private set;
    }

    /// <summary>Gets the policy covering retention of this sealed revision.</summary>
    internal string? FinalizedArtifactRetentionPolicy
    {
        get; private set;
    }

    /// <summary>Gets the preceding revision replaced by this revision, when applicable.</summary>
    public Guid? ReplacesDocumentId
    {
        get; private init;
    }

    /// <summary>Gets whether a reviewer must acknowledge source or template changes before this revision can be approved.</summary>
    public bool RequiresManualReview
    {
        get; private set;
    }

    /// <summary>Gets why this revision needed manual review, kept after the reviewer acknowledged the changes.</summary>
    public DocumentManualReviewReasons ManualReviewReasons
    {
        get; private set;
    }

    /// <summary>Gets the bounded reason code recorded when the document was voided.</summary>
    public DocumentVoidReason? VoidReason
    {
        get; private set;
    }

    /// <summary>Gets whether staff review can start, which a generated draft or one with requested changes allows.</summary>
    public bool CanBeginReview => Status is DocumentStatus.DraftGenerated or DocumentStatus.ChangesRequested;

    /// <summary>Gets whether this contract revision may be assessed before approval or finalization.</summary>
    public bool CanAssessReviewFreshness => Type != DocumentType.PaymentInstructions
        && Status is DocumentStatus.InReview or DocumentStatus.Approved;

    /// <summary>Gets whether this revision is the finalized, customer-issued version.</summary>
    public bool IsFinalized => Status == DocumentStatus.Finalized;

    /// <summary>Gets whether this revision was voided or superseded and can no longer be issued.</summary>
    public bool IsRetired => Status is DocumentStatus.Voided or DocumentStatus.Superseded;

    /// <summary>Gets whether this revision has a finalized artifact that can be downloaded.</summary>
    public bool HasAvailableFinalizedArtifact => IsFinalized
        && _hasFinalizedArtifact
        && !string.IsNullOrWhiteSpace(FinalizedArtifactName);

    /// <summary>
    /// Gets whether lifecycle changes and downloads go through the payment instruction workflow, which
    /// rechecks approved terms and verified recipients.
    /// </summary>
    public bool RequiresPaymentInstructionWorkflow => Type == DocumentType.PaymentInstructions;

    /// <summary>Gets an independent copy of the artifact bytes when the revision holds them in memory.</summary>
    public ReadOnlyMemory<byte>? CopyFinalizedArtifactContent() => _finalizedArtifact?.CopyContent();

    /// <summary>Creates the initial document draft revision.</summary>
    internal static Result<DocumentDraft> Create(
        Guid bookingId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        long brandingSourceRevision,
        DateTime createdAt) => Create(
            bookingId,
            type,
            audience,
            templateId,
            templateVersion,
            sourceVersion,
            fields,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            "#000000",
            "#000000",
            "#ffffff",
            "#000000",
            "system-ui, sans-serif",
            "system-ui, sans-serif",
            brandingName,
            brandingSourceRevision,
            createdAt);

    /// <summary>Creates the initial document draft revision.</summary>
    internal static Result<DocumentDraft> Create(
        Guid? bookingId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText,
        long brandingSourceRevision,
        DateTime createdAt,
        Guid? tourId = null)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var fieldList = fields.ToList();
        var validation = Validate(
            bookingId,
            tourId,
            type,
            audience,
            templateId,
            templateVersion,
            sourceVersion,
            fieldList,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            brandingPrimaryColor,
            brandingAccentColor,
            brandingBackgroundColor,
            brandingTextColor,
            brandingHeadingFontFamily,
            brandingBodyFontFamily,
            brandingFooterText,
            brandingSourceRevision);
        if (validation.IsFailure)
        {
            return validation.ConvertError<DocumentDraft>();
        }

        var ownedFields = fieldList
            .Select((field, index) => field.CopyForOwnership(index))
            .ToList();
        return Result.Ok(new DocumentDraft(
            bookingId,
            type,
            audience,
            templateId,
            templateVersion,
            1,
            sourceVersion,
            ownedFields,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            brandingPrimaryColor,
            brandingAccentColor,
            brandingBackgroundColor,
            brandingTextColor,
            brandingHeadingFontFamily,
            brandingBodyFontFamily,
            brandingFooterText,
            brandingSourceRevision,
            createdAt)
        {
            TourId = tourId
        });
    }

    /// <summary>Creates a replacement draft with refreshed source data.</summary>
    internal Result<DocumentDraft> CreateRevision(
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        long brandingSourceRevision,
        DateTime createdAt) => CreateRevision(
            templateId,
            templateVersion,
            sourceVersion,
            fields,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            "#000000",
            "#000000",
            "#ffffff",
            "#000000",
            "system-ui, sans-serif",
            "system-ui, sans-serif",
            brandingName,
            brandingSourceRevision,
            createdAt);

    /// <summary>Creates a replacement draft with refreshed source data.</summary>
    internal Result<DocumentDraft> CreateRevision(
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText,
        long brandingSourceRevision,
        DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var fieldList = fields.ToList();
        var validation = Validate(
            BookingId,
            TourId,
            Type,
            Audience,
            templateId,
            templateVersion,
            sourceVersion,
            fieldList,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            brandingPrimaryColor,
            brandingAccentColor,
            brandingBackgroundColor,
            brandingTextColor,
            brandingHeadingFontFamily,
            brandingBodyFontFamily,
            brandingFooterText,
            brandingSourceRevision);
        if (validation.IsFailure)
        {
            return validation.ConvertError<DocumentDraft>();
        }

        var ownedFields = fieldList
            .Select((field, index) => field.CopyForOwnership(
                index,
                _fields.FirstOrDefault(previous => previous.FieldId == field.FieldId)))
            .ToList();
        return Result.Ok(new DocumentDraft(
            BookingId,
            Type,
            Audience,
            templateId,
            templateVersion,
            Revision + 1,
            sourceVersion,
            ownedFields,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            brandingPrimaryColor,
            brandingAccentColor,
            brandingBackgroundColor,
            brandingTextColor,
            brandingHeadingFontFamily,
            brandingBodyFontFamily,
            brandingFooterText,
            brandingSourceRevision,
            createdAt,
            Id,
            DocumentLineageId)
        {
            TourId = TourId
        });
    }

    /// <summary>Creates the first revision of a draft that belongs to an existing document lineage.</summary>
    internal static Result<DocumentDraft> CreateForLineage(
        Guid documentLineageId,
        Guid? bookingId,
        Guid? tourId,
        DocumentType type,
        DocumentAudience audience,
        DocumentDraftContent content,
        DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(content);
        var travelers = ValidateTravelers(bookingId, content.TravelerCustomerIds);
        if (travelers.IsFailure)
        {
            return travelers.ConvertError<DocumentDraft>();
        }

        var result = Create(
            bookingId,
            type,
            audience,
            content.TemplateId,
            content.TemplateVersion,
            content.SourceVersion,
            content.Fields,
            content.BrandingVersion,
            content.BrandingName,
            content.BrandingLogoUri,
            content.BrandingPrimaryColor,
            content.BrandingAccentColor,
            content.BrandingBackgroundColor,
            content.BrandingTextColor,
            content.BrandingHeadingFontFamily,
            content.BrandingBodyFontFamily,
            content.BrandingFooterText,
            content.BrandingSourceRevision,
            createdAt,
            tourId);
        if (result.IsSuccess)
        {
            result.Value.DocumentLineageId = documentLineageId;
            result.Value.TravelerCustomerIds = [.. content.TravelerCustomerIds];
        }

        return result;
    }

    /// <summary>Creates a validated replacement revision of this draft from new content.</summary>
    internal Result<DocumentDraft> CreateReplacement(
        DocumentDraftContent content,
        int revision,
        DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(content);
        var travelers = ValidateTravelers(BookingId, content.TravelerCustomerIds);
        if (travelers.IsFailure)
        {
            return travelers.ConvertError<DocumentDraft>();
        }

        var fieldList = content.Fields.ToList();
        var validation = Validate(
            BookingId,
            TourId,
            Type,
            Audience,
            content.TemplateId,
            content.TemplateVersion,
            content.SourceVersion,
            fieldList,
            content.BrandingVersion,
            content.BrandingName,
            content.BrandingLogoUri,
            content.BrandingPrimaryColor,
            content.BrandingAccentColor,
            content.BrandingBackgroundColor,
            content.BrandingTextColor,
            content.BrandingHeadingFontFamily,
            content.BrandingBodyFontFamily,
            content.BrandingFooterText,
            content.BrandingSourceRevision);
        if (validation.IsFailure)
        {
            return validation.ConvertError<DocumentDraft>();
        }

        var ownedFields = fieldList
            .Select((field, index) => field.CopyForOwnership(
                index,
                _fields.FirstOrDefault(previous => previous.FieldId == field.FieldId)))
            .ToList();
        var manualReviewReasons = ClassifyManualReview(content);
        return Result.Ok(new DocumentDraft(
            BookingId,
            Type,
            Audience,
            content.TemplateId,
            content.TemplateVersion,
            revision,
            content.SourceVersion,
            ownedFields,
            content.BrandingVersion,
            content.BrandingName,
            content.BrandingLogoUri,
            content.BrandingPrimaryColor,
            content.BrandingAccentColor,
            content.BrandingBackgroundColor,
            content.BrandingTextColor,
            content.BrandingHeadingFontFamily,
            content.BrandingBodyFontFamily,
            content.BrandingFooterText,
            content.BrandingSourceRevision,
            createdAt,
            Id,
            DocumentLineageId)
        {
            TourId = TourId,
            TravelerCustomerIds = [.. content.TravelerCustomerIds],
            ManualReviewReasons = manualReviewReasons,
            RequiresManualReview = RequiresManualReview || manualReviewReasons != DocumentManualReviewReasons.None
        });
    }

    private DocumentManualReviewReasons ClassifyManualReview(DocumentDraftContent content)
    {
        var reasons = RequiresManualReview ? ManualReviewReasons : DocumentManualReviewReasons.None;
        if (!string.Equals(SourceVersion, content.SourceVersion, StringComparison.Ordinal))
        {
            reasons |= DocumentManualReviewReasons.SourceChanged;
        }

        if (!string.Equals(TemplateVersion, content.TemplateVersion, StringComparison.Ordinal))
        {
            reasons |= DocumentManualReviewReasons.TemplateChanged;
        }

        return reasons;
    }

    /// <summary>Starts or restarts staff review.</summary>
    internal Result BeginReview(DateTime now)
    {
        if (!CanBeginReview)
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.InReview);
        }

        Status = DocumentStatus.InReview;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Records requested changes.</summary>
    internal Result RequestChanges(DateTime now)
    {
        if (Status is not (DocumentStatus.InReview or DocumentStatus.Approved))
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.ChangesRequested);
        }

        Status = DocumentStatus.ChangesRequested;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Updates a staff-editable field.</summary>
    internal Result UpdateField(string fieldId, string value, DateTime now)
    {
        if (Status is DocumentStatus.Finalized or DocumentStatus.Superseded or DocumentStatus.Voided)
        {
            return DocumentErrors.DocumentIsImmutable(Status);
        }

        var field = _fields.FirstOrDefault(item => item.FieldId == fieldId);
        if (field is null)
        {
            return DocumentErrors.FieldNotFound();
        }

        var result = field.SetStaffOverride(value);
        if (result.IsFailure)
        {
            return result;
        }

        Status = DocumentStatus.InReview;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Checks that the source data the draft was generated from is still current.</summary>
    /// <param name="currentSourceVersion">The version of the current source data.</param>
    /// <returns>A success result when the versions match; otherwise, a conflict requiring regeneration.</returns>
    internal Result EnsureSourceIsCurrent(string currentSourceVersion) =>
        string.Equals(SourceVersion, currentSourceVersion, StringComparison.Ordinal)
            ? Result.Ok()
            : DocumentErrors.SourceChangedSinceDraft();

    /// <summary>Classifies the revision's source and template freshness without changing the lifecycle.</summary>
    public DocumentReviewFreshnessWarnings AssessReviewFreshness(Option<string> currentSourceVersion)
    {
        if (!CanAssessReviewFreshness)
        {
            return DocumentReviewFreshnessWarnings.None;
        }

        var warnings = EnsureTemplateIsCurrent().IsFailure
            ? DocumentReviewFreshnessWarnings.TemplateChanged
            : DocumentReviewFreshnessWarnings.None;
        if (!currentSourceVersion.TryGetValue(out var version))
        {
            return warnings | DocumentReviewFreshnessWarnings.SourceUnavailable;
        }

        return EnsureSourceIsCurrent(version).IsFailure
            ? warnings | DocumentReviewFreshnessWarnings.SourceChanged
            : warnings;
    }

    /// <summary>Checks that the document is under active staff review, which approval requires.</summary>
    internal Result EnsureCanApprove() =>
        Status == DocumentStatus.InReview
            ? Result.Ok()
            : DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Approved);

    /// <summary>Checks that the document is approved, which finalization requires.</summary>
    internal Result EnsureCanFinalize() =>
        Status == DocumentStatus.Approved
            ? Result.Ok()
            : DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Finalized);

    /// <summary>Checks that the template the draft was generated from is still the current version.</summary>
    /// <returns>A success result when the template is current; otherwise, a conflict requiring regeneration.</returns>
    internal Result EnsureTemplateIsCurrent() => EnsureTemplateIsCurrent(DocumentTemplates.Registry);

    /// <summary>Checks that the template the draft was generated from is the current version in a registry.</summary>
    /// <param name="registry">The template registry to check against.</param>
    /// <returns>A success result when the template is current; otherwise, a conflict requiring regeneration.</returns>
    internal Result EnsureTemplateIsCurrent(DocumentTemplateRegistry registry) =>
        registry.IsCurrent(TemplateId, TemplateVersion)
            ? Result.Ok()
            : DocumentErrors.TemplateChangedSinceDraft();

    /// <summary>Acknowledges the source or template changes of a revision under active staff review.</summary>
    internal Result AcknowledgeChanges(DateTime now)
    {
        if (Status != DocumentStatus.InReview)
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.InReview);
        }

        if (!RequiresManualReview)
        {
            return DocumentErrors.NoManualReviewPending();
        }

        RequiresManualReview = false;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Approves a document under active staff review.</summary>
    internal Result Approve(DateTime now)
    {
        var canApprove = EnsureCanApprove();
        if (canApprove.IsFailure)
        {
            return canApprove;
        }

        if (RequiresManualReview)
        {
            return DocumentErrors.ManualReviewRequired();
        }

        Status = DocumentStatus.Approved;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Seals the deterministic final artifact for an approved revision.</summary>
    internal Result Finalize(byte[] artifactContent, DateTime now, string? rendererVersion = null)
    {
        ArgumentNullException.ThrowIfNull(artifactContent);

        var canFinalize = EnsureCanFinalize();
        if (canFinalize.IsFailure)
        {
            return canFinalize;
        }

        return Seal(artifactContent, now, rendererVersion);
    }

    /// <summary>
    /// Seals the artifact a restore replay rendered for a revision the source of record finalized, with the recorded time.
    /// The source decided the review and approval, so the revision need not be approved; a revision that is already
    /// finalized or retired is a state conflict.
    /// </summary>
    internal Result RestoreFinalization(byte[] artifactContent, DateTime finalizedAt, string? rendererVersion)
    {
        ArgumentNullException.ThrowIfNull(artifactContent);

        return FinalizedAt is null
            ? Seal(artifactContent, finalizedAt, rendererVersion)
            : DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Finalized);
    }

    /// <summary>Returns whether the revision was sealed with an artifact of the given SHA-256 digest.</summary>
    internal bool HasSealedContent(string sha256) =>
        FinalizedAt is not null && string.Equals(FinalizedArtifactSha256, sha256, StringComparison.Ordinal);

    private Result Seal(byte[] artifactContent, DateTime now, string? rendererVersion)
    {
        if (artifactContent.Length == 0)
        {
            return DocumentErrors.ArtifactContentRequired();
        }

        if (artifactContent.Length > DocumentLimits.MaxFinalizedArtifactBytes)
        {
            return DocumentErrors.ArtifactContentTooLarge();
        }

        _finalizedArtifact = new DocumentArtifactBody(Id, artifactContent);
        _hasFinalizedArtifact = true;
        FinalizedArtifactLength = _finalizedArtifact.Length;
        FinalizedArtifactSha256 = _finalizedArtifact.GetSha256();
        FinalizedArtifactContentType = HtmlArtifactContentType;
        FinalizedArtifactRendererVersion = rendererVersion;
        FinalizedArtifactRetentionPolicy = ArtifactRetentionPolicyId;
        FinalizedArtifactName = $"document-{Id:N}-r{Revision}.html";
        FinalizedAt = now;
        RetentionExpiresAt = null;
        Status = DocumentStatus.Finalized;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Marks a finalized revision as replaced by a newer finalized revision.</summary>
    internal Result Supersede(DateTime now)
    {
        if (Status != DocumentStatus.Finalized)
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Superseded);
        }

        Status = DocumentStatus.Superseded;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>Voids a document with a known reason code.</summary>
    internal Result Void(DocumentVoidReason reason, DateTime now)
    {
        if (Status != DocumentStatus.Finalized)
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Voided);
        }

        if (!Enum.IsDefined(reason))
        {
            return DocumentErrors.VoidReasonInvalid();
        }

        VoidReason = reason;
        Status = DocumentStatus.Voided;
        UpdatedAt = now;
        return Result.Ok();
    }

    /// <summary>
    /// Voids a revision that the source of record voided, with the recorded reason and time. The source voided it while it
    /// was finalized, so a revision that a finalization of the same instant superseded on the restore is voided too.
    /// </summary>
    internal Result RestoreVoid(DocumentVoidReason reason, DateTime voidedAt)
    {
        if (Status is not (DocumentStatus.Finalized or DocumentStatus.Superseded))
        {
            return DocumentErrors.InvalidStatusTransition(Status, DocumentStatus.Voided);
        }

        if (!Enum.IsDefined(reason))
        {
            return DocumentErrors.VoidReasonInvalid();
        }

        VoidReason = reason;
        Status = DocumentStatus.Voided;
        UpdatedAt = voidedAt;
        return Result.Ok();
    }

    /// <summary>Gets whether this unfinalized draft is eligible for purge.</summary>
    public bool IsExpiredDraft(DateTime now) =>
        FinalizedAt is null
        && RetentionExpiresAt is { } retentionExpiresAt
        && retentionExpiresAt <= now;

    /// <summary>
    /// A booking document records the one or two distinct travelers of its booking; a tour document names no traveler.
    /// </summary>
    private static Result ValidateTravelers(Guid? bookingId, IReadOnlyList<Guid> travelerCustomerIds)
    {
        const string field = "travelerCustomerIds";
        if (travelerCustomerIds is null)
        {
            return DocumentErrors.ValueRequired(field);
        }

        if (bookingId is null)
        {
            return travelerCustomerIds.Count == 0 ? Result.Ok() : DocumentErrors.InvalidValue(field);
        }

        if (travelerCustomerIds.Count == 0)
        {
            return DocumentErrors.ValueRequired(field);
        }

        return travelerCustomerIds.Count <= DocumentLimits.MaxTravelersPerBooking
            && !travelerCustomerIds.Contains(Guid.Empty)
            && travelerCustomerIds.Distinct().Count() == travelerCustomerIds.Count
            ? Result.Ok()
            : DocumentErrors.InvalidValue(field);
    }

    private static Result Validate(
        Guid? bookingId,
        Guid? tourId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        List<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText,
        long brandingSourceRevision)
    {
        var metadataValidation = ValidateDocumentMetadata(
            bookingId,
            tourId,
            type,
            audience,
            templateId,
            templateVersion,
            sourceVersion,
            brandingVersion,
            brandingName,
            brandingLogoUri,
            brandingSourceRevision);
        if (metadataValidation.IsFailure)
        {
            return metadataValidation;
        }

        var brandingTokenValidation = ValidateBrandingTokens(
            brandingPrimaryColor,
            brandingAccentColor,
            brandingBackgroundColor,
            brandingTextColor,
            brandingHeadingFontFamily,
            brandingBodyFontFamily,
            brandingFooterText);
        if (brandingTokenValidation.IsFailure)
        {
            return brandingTokenValidation;
        }

        return ValidateFields(fields);
    }

    private static Result ValidateDocumentMetadata(
        Guid? bookingId,
        Guid? tourId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        long brandingSourceRevision)
    {
        if (bookingId == Guid.Empty || (bookingId is null && tourId is null))
        {
            return DocumentErrors.ValueRequired("bookingId");
        }

        if (tourId == Guid.Empty || (bookingId is not null && tourId is not null))
        {
            return DocumentErrors.InvalidValue("tourId");
        }

        if (!Enum.IsDefined(type))
        {
            return DocumentErrors.InvalidValue("documentType");
        }

        if (!Enum.IsDefined(audience))
        {
            return DocumentErrors.InvalidValue("documentAudience");
        }

        if (string.IsNullOrWhiteSpace(templateId))
        {
            return DocumentErrors.ValueRequired("templateId");
        }

        if (templateId.Length > DocumentLimits.MaxTemplateIdLength)
        {
            return DocumentErrors.ValueTooLong("templateId", DocumentLimits.MaxTemplateIdLength);
        }

        if (string.IsNullOrWhiteSpace(templateVersion))
        {
            return DocumentErrors.ValueRequired("templateVersion");
        }

        if (templateVersion.Length > DocumentLimits.MaxTemplateVersionLength)
        {
            return DocumentErrors.ValueTooLong("templateVersion", DocumentLimits.MaxTemplateVersionLength);
        }

        if (string.IsNullOrWhiteSpace(sourceVersion))
        {
            return DocumentErrors.ValueRequired("sourceVersion");
        }

        if (sourceVersion.Length > DocumentLimits.MaxSourceVersionLength)
        {
            return DocumentErrors.ValueTooLong("sourceVersion", DocumentLimits.MaxSourceVersionLength);
        }

        if (string.IsNullOrWhiteSpace(brandingVersion))
        {
            return DocumentErrors.ValueRequired("brandingVersion");
        }

        if (brandingVersion.Length > DocumentLimits.MaxBrandingVersionLength)
        {
            return DocumentErrors.ValueTooLong("brandingVersion", DocumentLimits.MaxBrandingVersionLength);
        }

        if (brandingSourceRevision <= 0)
        {
            return DocumentErrors.InvalidValue("brandingSourceRevision");
        }

        if (string.IsNullOrWhiteSpace(brandingName))
        {
            return DocumentErrors.ValueRequired("brandingName");
        }

        if (brandingName.Length > DocumentLimits.MaxBrandingNameLength)
        {
            return DocumentErrors.ValueTooLong("brandingName", DocumentLimits.MaxBrandingNameLength);
        }

        return ValidateBrandingLogoUri(brandingLogoUri);
    }

    private static Result ValidateBrandingTokens(
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText)
    {
        foreach (var (field, value) in new[]
        {
            ("brandingPrimaryColor", brandingPrimaryColor),
            ("brandingAccentColor", brandingAccentColor),
            ("brandingBackgroundColor", brandingBackgroundColor),
            ("brandingTextColor", brandingTextColor),
            ("brandingHeadingFontFamily", brandingHeadingFontFamily),
            ("brandingBodyFontFamily", brandingBodyFontFamily),
            ("brandingFooterText", brandingFooterText),
        })
        {
            var validation = ValidateBrandingToken(field, value);
            if (validation.IsFailure)
            {
                return validation;
            }
        }

        return Result.Ok();
    }

    private static Result ValidateFields(List<DocumentField> fields)
    {
        var duplicateField = fields
            .GroupBy(field => field.FieldId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Skip(1).Any());
        if (duplicateField is not null)
        {
            return DocumentErrors.DuplicateFieldId(duplicateField.Key);
        }

        if (fields.Count == 0)
        {
            return DocumentErrors.ValueRequired("fields");
        }

        var unclassified = fields.FirstOrDefault(field => field.PrivacyClassification == DocumentPrivacyClassification.Unclassified);
        if (unclassified is not null)
        {
            return DocumentErrors.UnclassifiedField(unclassified.FieldId);
        }

        return Result.Ok();
    }

    private static Result ValidateBrandingToken(string field, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DocumentErrors.ValueRequired(field);
        }

        return value.Length > DocumentLimits.MaxBrandingTokenLength
            ? DocumentErrors.ValueTooLong(field, DocumentLimits.MaxBrandingTokenLength)
            : Result.Ok();
    }

    private static Result ValidateBrandingLogoUri(Uri? brandingLogoUri)
    {
        if (brandingLogoUri?.OriginalString.Length > DocumentLimits.MaxBrandingLogoUriLength)
        {
            return DocumentErrors.ValueTooLong("brandingLogoUri", DocumentLimits.MaxBrandingLogoUriLength);
        }

        return brandingLogoUri is not null &&
            WebAssetUriSanitizer.NormalizeRasterDataImage(brandingLogoUri.OriginalString, DocumentLimits.MaxBrandingLogoUriLength) is null
                ? DocumentErrors.InvalidValue("brandingLogoUri")
                : Result.Ok();
    }

}
