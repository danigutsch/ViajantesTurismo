namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>What one response of a public gallery read said about its status and caching.</summary>
/// <param name="Status">The response status.</param>
/// <param name="NoStore">Whether the response forbade storing, or null when it sent no <c>Cache-Control</c>.</param>
internal sealed record PublicGalleryResponse(HttpStatusCode Status, bool? NoStore);
