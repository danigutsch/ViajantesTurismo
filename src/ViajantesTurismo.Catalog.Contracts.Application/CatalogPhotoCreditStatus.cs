using System.Text.Json.Serialization;

namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>The review state of a photo credit.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CatalogPhotoCreditStatus>))]
public enum CatalogPhotoCreditStatus
{
    /// <summary>The credit is recorded and waits for approval.</summary>
    Recorded = 0,

    /// <summary>The credit is approved and waits for publication.</summary>
    Approved = 1,

    /// <summary>The credit appears with the photo in the public Gallery.</summary>
    Published = 2,

    /// <summary>The credit was withdrawn from public output.</summary>
    Withdrawn = 3,
}
