using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;

namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>The reviewed fields of a photo credit, which are the only fields the public Gallery may show.</summary>
/// <param name="CreatorName">The public credit name of the photo's creator.</param>
/// <param name="CreatorKind">Whether the creator is a person or an organization, when the review established it.</param>
/// <param name="WorkTitle">The original title of the work as supplied by its source, kept apart from the localized photo label.</param>
/// <param name="SourceUrl">The public address of the original work.</param>
/// <param name="License">The rights declaration established by the review.</param>
/// <param name="LicenseTermsUrl">The address of the declared terms.</param>
public sealed record PhotoCreditFields(
    string CreatorName,
    ContentCreditEntityKind CreatorKind,
    string? WorkTitle,
    WebUrl? SourceUrl,
    ContentLicenseKind License,
    WebUrl? LicenseTermsUrl);
