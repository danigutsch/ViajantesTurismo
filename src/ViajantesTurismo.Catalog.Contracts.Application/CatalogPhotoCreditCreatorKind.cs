using System.Text.Json.Serialization;

namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>Whether the credited creator is a person or an organization.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CatalogPhotoCreditCreatorKind>))]
public enum CatalogPhotoCreditCreatorKind
{
    /// <summary>The review did not establish the kind of creator.</summary>
    Unknown = 0,

    /// <summary>The creator is a person.</summary>
    Person = 1,

    /// <summary>The creator is an organization.</summary>
    Organization = 2,
}
