using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>The reviewed public fields of a photo credit.</summary>
/// <remarks>
/// These are the only credit fields the public Gallery shows. The original work title is the title supplied by the
/// photo's source and stays separate from the localized caption and alternative text.
/// </remarks>
public sealed record CatalogPhotoCreditDto
{
    /// <summary>Gets the public credit name of the creator.</summary>
    [Required, StringLength(ContractConstants.MaxPhotoCreditTextLength)]
    public required string CreatorName
    {
        get; init;
    }

    /// <summary>Gets whether the creator is a person or an organization.</summary>
    public CatalogPhotoCreditCreatorKind CreatorKind
    {
        get; init;
    }

    /// <summary>Gets the original title of the work, when the source supplies one.</summary>
    [StringLength(ContractConstants.MaxPhotoCreditTextLength)]
    public string? WorkTitle
    {
        get; init;
    }

    /// <summary>Gets the public address of the original work.</summary>
    public Uri? SourceUrl
    {
        get; init;
    }

    /// <summary>Gets the reviewed rights declaration.</summary>
    public CatalogPhotoCreditLicense License
    {
        get; init;
    }

    /// <summary>Gets the address of the declared terms.</summary>
    public Uri? LicenseTermsUrl
    {
        get; init;
    }
}
