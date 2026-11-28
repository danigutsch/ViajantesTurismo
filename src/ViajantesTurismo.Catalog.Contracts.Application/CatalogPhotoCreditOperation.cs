using System.Text.Json.Serialization;

namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>An audited photo credit operation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CatalogPhotoCreditOperation>))]
public enum CatalogPhotoCreditOperation
{
    /// <summary>The credit was recorded or revised.</summary>
    Record = 0,

    /// <summary>The credit was approved.</summary>
    Approve = 1,

    /// <summary>The credit was published.</summary>
    Publish = 2,

    /// <summary>The credit was withdrawn.</summary>
    Withdraw = 3,
}
