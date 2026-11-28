using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Maps photo credits between the Catalog contracts and the domain.</summary>
public static class PhotoCreditContract
{
    /// <summary>Maps recorded credit fields to their contract.</summary>
    /// <param name="fields">The recorded fields.</param>
    /// <returns>The contract fields.</returns>
    public static CatalogPhotoCreditDto ToDto(PhotoCreditFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        return new CatalogPhotoCreditDto
        {
            CreatorName = fields.CreatorName,
            CreatorKind = ToContract(fields.CreatorKind),
            WorkTitle = fields.WorkTitle,
            SourceUrl = fields.SourceUrl is { } source ? new Uri(source.Value, UriKind.Absolute) : null,
            License = ToContract(fields.License),
            LicenseTermsUrl = fields.LicenseTermsUrl is { } terms ? new Uri(terms.Value, UriKind.Absolute) : null,
        };
    }

    /// <summary>Maps a credit to its public contract, only while it is published.</summary>
    /// <param name="credit">The image's credit, if any.</param>
    /// <returns>The public credit, or <see langword="null"/> when the credit is absent or not published.</returns>
    public static CatalogPhotoCreditDto? ToPublicDto(PhotoCredit? credit) =>
        credit?.GetPublicCredit() is null ? null : ToDto(credit.Fields);

    /// <summary>Maps a credit and its audit history to the administrator's review contract.</summary>
    /// <param name="review">The credit review.</param>
    /// <returns>The review contract.</returns>
    public static CatalogPhotoCreditReviewDto ToReviewDto(PhotoCreditReview review)
    {
        ArgumentNullException.ThrowIfNull(review);

        return new CatalogPhotoCreditReviewDto(
            review.Credit.ImageId,
            ToContract(review.Credit.Status),
            ToDto(review.Credit.Fields),
            [.. review.Audit.Select(record => new CatalogPhotoCreditAuditEntryDto(ToContract(record.Operation), record.ActorId, record.OccurredAt))]);
    }

    /// <summary>Maps contract fields to domain fields, validating the addresses.</summary>
    /// <param name="dto">The submitted credit fields.</param>
    /// <returns>The domain fields, or field errors for invalid addresses.</returns>
    public static Result<PhotoCreditFields> ToFields(CatalogPhotoCreditDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var source = Address(errors, dto.SourceUrl, nameof(CatalogPhotoCreditDto.SourceUrl), "Source address");
        var terms = Address(errors, dto.LicenseTermsUrl, nameof(CatalogPhotoCreditDto.LicenseTermsUrl), "Terms address");
        return errors.Count > 0
            ? Result.Invalid<PhotoCreditFields>("Photo credit is invalid.", errors)
            : Result.Ok(new PhotoCreditFields(dto.CreatorName, ToDomain(dto.CreatorKind), dto.WorkTitle, source, ToDomain(dto.License), terms));
    }

    private static WebUrl? Address(Dictionary<string, string[]> errors, Uri? address, string field, string label)
    {
        if (address is null)
        {
            return null;
        }

        var result = WebUrl.Create(address.OriginalString, field, label);
        if (result.IsSuccess)
        {
            return result.Value;
        }

        errors[field] = [.. result.ErrorDetails?.ValidationErrors?.Values.SelectMany(messages => messages) ?? [$"{label} must be an absolute web address."]];
        return null;
    }

    private static CatalogPhotoCreditCreatorKind ToContract(ContentCreditEntityKind kind) => kind switch
    {
        ContentCreditEntityKind.Person => CatalogPhotoCreditCreatorKind.Person,
        ContentCreditEntityKind.Organization => CatalogPhotoCreditCreatorKind.Organization,
        _ => CatalogPhotoCreditCreatorKind.Unknown,
    };

    private static ContentCreditEntityKind ToDomain(CatalogPhotoCreditCreatorKind kind) => kind switch
    {
        CatalogPhotoCreditCreatorKind.Person => ContentCreditEntityKind.Person,
        CatalogPhotoCreditCreatorKind.Organization => ContentCreditEntityKind.Organization,
        _ => ContentCreditEntityKind.Unknown,
    };

    private static CatalogPhotoCreditLicense ToContract(ContentLicenseKind license) => license switch
    {
        ContentLicenseKind.ReservedRights => CatalogPhotoCreditLicense.Copyright,
        ContentLicenseKind.CustomTerms => CatalogPhotoCreditLicense.CustomTerms,
        ContentLicenseKind.Permission => CatalogPhotoCreditLicense.Permission,
        ContentLicenseKind.CcBy => CatalogPhotoCreditLicense.CcBy,
        ContentLicenseKind.CcBySa => CatalogPhotoCreditLicense.CcBySa,
        ContentLicenseKind.CcByNd => CatalogPhotoCreditLicense.CcByNd,
        ContentLicenseKind.CcByNc => CatalogPhotoCreditLicense.CcByNc,
        ContentLicenseKind.CcByNcSa => CatalogPhotoCreditLicense.CcByNcSa,
        ContentLicenseKind.CcByNcNd => CatalogPhotoCreditLicense.CcByNcNd,
        ContentLicenseKind.Cc0 => CatalogPhotoCreditLicense.Cc0,
        ContentLicenseKind.PublicDomainMark => CatalogPhotoCreditLicense.PublicDomainMark,
        _ => CatalogPhotoCreditLicense.Unknown,
    };

    private static ContentLicenseKind ToDomain(CatalogPhotoCreditLicense license) => license switch
    {
        CatalogPhotoCreditLicense.Copyright => ContentLicenseKind.ReservedRights,
        CatalogPhotoCreditLicense.CustomTerms => ContentLicenseKind.CustomTerms,
        CatalogPhotoCreditLicense.Permission => ContentLicenseKind.Permission,
        CatalogPhotoCreditLicense.CcBy => ContentLicenseKind.CcBy,
        CatalogPhotoCreditLicense.CcBySa => ContentLicenseKind.CcBySa,
        CatalogPhotoCreditLicense.CcByNd => ContentLicenseKind.CcByNd,
        CatalogPhotoCreditLicense.CcByNc => ContentLicenseKind.CcByNc,
        CatalogPhotoCreditLicense.CcByNcSa => ContentLicenseKind.CcByNcSa,
        CatalogPhotoCreditLicense.CcByNcNd => ContentLicenseKind.CcByNcNd,
        CatalogPhotoCreditLicense.Cc0 => ContentLicenseKind.Cc0,
        CatalogPhotoCreditLicense.PublicDomainMark => ContentLicenseKind.PublicDomainMark,
        _ => ContentLicenseKind.Unknown,
    };

    private static CatalogPhotoCreditStatus ToContract(PhotoCreditStatus status) => status switch
    {
        PhotoCreditStatus.Approved => CatalogPhotoCreditStatus.Approved,
        PhotoCreditStatus.Published => CatalogPhotoCreditStatus.Published,
        PhotoCreditStatus.Withdrawn => CatalogPhotoCreditStatus.Withdrawn,
        _ => CatalogPhotoCreditStatus.Recorded,
    };

    private static CatalogPhotoCreditOperation ToContract(PhotoCreditOperation operation) => operation switch
    {
        PhotoCreditOperation.Approve => CatalogPhotoCreditOperation.Approve,
        PhotoCreditOperation.Publish => CatalogPhotoCreditOperation.Publish,
        PhotoCreditOperation.Withdraw => CatalogPhotoCreditOperation.Withdraw,
        _ => CatalogPhotoCreditOperation.Record,
    };
}
