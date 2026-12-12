namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Holds the text that a person types for an uploaded image.</summary>
/// <param name="AltText">The image description.</param>
/// <param name="Caption">The optional caption.</param>
internal sealed record CatalogImageText(string? AltText, string? Caption);
