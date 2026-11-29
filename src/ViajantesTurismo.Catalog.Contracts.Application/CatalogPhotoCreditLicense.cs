using System.Text.Json.Serialization;

namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>The reviewed rights declaration of a photo credit.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CatalogPhotoCreditLicense>))]
public enum CatalogPhotoCreditLicense
{
    /// <summary>The rights status has not been established; no license is published.</summary>
    Unknown = 0,

    /// <summary>The rights holder keeps all rights under copyright.</summary>
    Copyright = 1,

    /// <summary>Terms supplied by the rights holder outside the standard tools.</summary>
    CustomTerms = 2,

    /// <summary>Separate permission from the rights holder.</summary>
    Permission = 3,

    /// <summary>Creative Commons Attribution.</summary>
    CcBy = 4,

    /// <summary>Creative Commons Attribution-ShareAlike.</summary>
    CcBySa = 5,

    /// <summary>Creative Commons Attribution-NoDerivatives.</summary>
    CcByNd = 6,

    /// <summary>Creative Commons Attribution-NonCommercial.</summary>
    CcByNc = 7,

    /// <summary>Creative Commons Attribution-NonCommercial-ShareAlike.</summary>
    CcByNcSa = 8,

    /// <summary>Creative Commons Attribution-NonCommercial-NoDerivatives.</summary>
    CcByNcNd = 9,

    /// <summary>The CC0 public domain dedication.</summary>
    Cc0 = 10,

    /// <summary>The Public Domain Mark.</summary>
    PublicDomainMark = 11,
}
