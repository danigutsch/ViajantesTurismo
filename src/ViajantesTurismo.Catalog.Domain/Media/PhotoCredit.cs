using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using SharedKernel.InputNormalization;
using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>The reviewed public credit of one Catalog photo and its publication state.</summary>
/// <remarks>
/// A photo has at most one credit, which applies wherever the photo appears in the Gallery. Only the reviewed fields in
/// <see cref="PhotoCreditFields"/> are kept here, and only a <see cref="PhotoCreditStatus.Published"/> credit reaches
/// public output. The legacy attribution and copyright text on <see cref="PublicMediaImage"/> stays private and never
/// supplies a credit name, title or license.
/// </remarks>
public sealed class PhotoCredit
{
    private PhotoCredit(Guid imageId, PhotoCreditFields fields)
    {
        ImageId = imageId;
        CreatorName = fields.CreatorName;
        Apply(fields);
    }

    /// <summary>DO NOT USE. Required by Entity Framework Core for materialization.</summary>
    [UsedImplicitly]
    private PhotoCredit()
    {
        CreatorName = string.Empty;
    }

    /// <summary>Gets the credited image.</summary>
    public Guid ImageId
    {
        get; private set;
    }

    /// <summary>Gets the public credit name of the photo's creator.</summary>
    public string CreatorName
    {
        get; private set;
    }

    /// <summary>Gets whether the creator is a person or an organization, when known.</summary>
    public ContentCreditEntityKind CreatorKind
    {
        get; private set;
    }

    /// <summary>Gets the original title of the work, kept apart from the localized photo label.</summary>
    public string? WorkTitle
    {
        get; private set;
    }

    /// <summary>Gets the public address of the original work.</summary>
    public WebUrl? SourceUrl
    {
        get; private set;
    }

    /// <summary>Gets the reviewed rights declaration.</summary>
    public ContentLicenseKind License
    {
        get; private set;
    }

    /// <summary>Gets the address of the declared terms.</summary>
    public WebUrl? LicenseTermsUrl
    {
        get; private set;
    }

    /// <summary>Gets the review state.</summary>
    public PhotoCreditStatus Status
    {
        get; private set;
    }

    /// <summary>Gets a value indicating whether the credit appears in public output.</summary>
    public bool IsPublished => Status == PhotoCreditStatus.Published;

    /// <summary>Gets the recorded fields.</summary>
    public PhotoCreditFields Fields => new(CreatorName, CreatorKind, WorkTitle, SourceUrl, License, LicenseTermsUrl);

    /// <summary>Records a credit for an image. The credit stays private until it is approved and published.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="fields">The reviewed credit fields.</param>
    /// <returns>The recorded credit, or field validation errors.</returns>
    /// <exception cref="ArgumentException"><paramref name="imageId"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="fields"/> is <see langword="null"/>.</exception>
    public static Result<PhotoCredit> Record(Guid imageId, PhotoCreditFields fields)
    {
        if (imageId == Guid.Empty)
        {
            throw new ArgumentException("A photo credit requires an image identifier.", nameof(imageId));
        }

        ArgumentNullException.ThrowIfNull(fields);

        var sanitized = Sanitize(fields);
        var errors = Validate(sanitized);
        return errors.Count > 0 ? PhotoCreditErrors.Invalid(errors) : Result.Ok(new PhotoCredit(imageId, sanitized));
    }

    /// <summary>Replaces the recorded fields. A revised credit leaves public output until it is approved and published again.</summary>
    /// <param name="fields">The reviewed credit fields.</param>
    /// <returns>A success, or field validation errors that leave the credit unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fields"/> is <see langword="null"/>.</exception>
    public Result Revise(PhotoCreditFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var sanitized = Sanitize(fields);
        var errors = Validate(sanitized);
        if (errors.Count > 0)
        {
            return Result.Invalid("Photo credit is invalid.", errors);
        }

        Apply(sanitized);
        return Result.Ok();
    }

    /// <summary>Approves the recorded fields for publication.</summary>
    /// <returns>A success, or a conflict when the credit is not awaiting approval.</returns>
    public Result Approve()
    {
        if (Status != PhotoCreditStatus.Recorded)
        {
            return PhotoCreditErrors.NotAwaitingApproval();
        }

        Status = PhotoCreditStatus.Approved;
        return Result.Ok();
    }

    /// <summary>Publishes the approved fields with the photo.</summary>
    /// <returns>A success, or a conflict when the credit is not approved.</returns>
    public Result Publish()
    {
        if (Status != PhotoCreditStatus.Approved)
        {
            return PhotoCreditErrors.NotApproved();
        }

        Status = PhotoCreditStatus.Published;
        return Result.Ok();
    }

    /// <summary>Withdraws the credit, removing it from public output at once. The photo itself stays published.</summary>
    /// <returns>A success, or a conflict when the credit is already withdrawn.</returns>
    public Result Withdraw()
    {
        if (Status == PhotoCreditStatus.Withdrawn)
        {
            return PhotoCreditErrors.AlreadyWithdrawn();
        }

        Status = PhotoCreditStatus.Withdrawn;
        return Result.Ok();
    }

    /// <summary>Gets the public credit for display and image metadata, only while the credit is published.</summary>
    /// <returns>The approved public fields, or <see langword="null"/> when the credit is not published.</returns>
    public PublicContentCredit? GetPublicCredit() => IsPublished && TryCreateAttribution(Fields, out var attribution, out _)
        ? attribution.ToPublicCredit()
        : null;

    private void Apply(PhotoCreditFields fields)
    {
        CreatorName = fields.CreatorName;
        CreatorKind = fields.CreatorKind;
        WorkTitle = fields.WorkTitle;
        SourceUrl = fields.SourceUrl;
        License = fields.License;
        LicenseTermsUrl = fields.LicenseTermsUrl;
        Status = PhotoCreditStatus.Recorded;
    }

    private static PhotoCreditFields Sanitize(PhotoCreditFields fields) => fields with
    {
        CreatorName = StringSanitizer.Sanitize(fields.CreatorName) ?? string.Empty,
        WorkTitle = Optional(fields.WorkTitle),
    };

    private static string? Optional(string? value) => StringSanitizer.Sanitize(value) is { Length: > 0 } sanitized ? sanitized : null;

    private static Dictionary<string, string[]> Validate(PhotoCreditFields fields)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(fields.CreatorName))
        {
            errors[nameof(PhotoCreditFields.CreatorName)] = ["The credit name is required."];
        }

        MaxLength(errors, nameof(PhotoCreditFields.CreatorName), fields.CreatorName, CatalogDomainLimits.MaxPhotoCreditTextLength);
        MaxLength(errors, nameof(PhotoCreditFields.WorkTitle), fields.WorkTitle, CatalogDomainLimits.MaxPhotoCreditTextLength);
        MaxLength(errors, nameof(PhotoCreditFields.SourceUrl), fields.SourceUrl?.Value, CatalogDomainLimits.MaxPhotoCreditUrlLength);
        MaxLength(errors, nameof(PhotoCreditFields.LicenseTermsUrl), fields.LicenseTermsUrl?.Value, CatalogDomainLimits.MaxPhotoCreditUrlLength);
        if (!Enum.IsDefined(fields.CreatorKind))
        {
            errors[nameof(PhotoCreditFields.CreatorKind)] = ["The creator kind is not defined."];
        }

        if (errors.Count == 0 && !TryCreateAttribution(fields, out _, out var rightsErrors))
        {
            foreach (var (field, messages) in rightsErrors)
            {
                errors[field] = messages;
            }
        }

        return errors;
    }

    private static void MaxLength(Dictionary<string, string[]> errors, string field, string? value, int maxLength)
    {
        if (value?.Length > maxLength)
        {
            errors[field] = [$"{field} cannot exceed {maxLength} characters."];
        }
    }

    private static bool TryCreateAttribution(
        PhotoCreditFields fields,
        [NotNullWhen(true)] out ContentAttribution? attribution,
        out Dictionary<string, string[]> errors)
    {
        errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        attribution = null;
        var license = ContentLicense.Create(fields.License, termsUrl: fields.LicenseTermsUrl?.Value);
        if (license.IsFailure)
        {
            AddRightsErrors(errors, license.ErrorDetails?.ValidationErrors);
            return false;
        }

        var result = ContentAttribution.Create(new ContentAttributionDefinition
        {
            Title = fields.WorkTitle,
            Parties = [new ContentCreditParty(fields.CreatorName, ContentCreditRole.Creator, fields.CreatorKind)],
            OriginalSourceUrl = fields.SourceUrl?.Value,
            License = license.Value,
        });
        if (result.IsFailure)
        {
            AddRightsErrors(errors, result.ErrorDetails?.ValidationErrors);
            return false;
        }

        attribution = result.Value;
        return true;
    }

    private static void AddRightsErrors(Dictionary<string, string[]> errors, IReadOnlyDictionary<string, IReadOnlyList<string>>? rightsErrors)
    {
        foreach (var (field, messages) in rightsErrors ?? new Dictionary<string, IReadOnlyList<string>>())
        {
            errors[FieldName(field)] = [.. messages];
        }
    }

    /// <summary>Maps a rights field to the reviewed field; sanitized text already satisfies the one-line text rules.</summary>
    private static string FieldName(string rightsField) => rightsField switch
    {
        "originalSourceUrl" => nameof(PhotoCreditFields.SourceUrl),
        "termsUrl" => nameof(PhotoCreditFields.LicenseTermsUrl),
        _ => nameof(PhotoCreditFields.License),
    };
}
