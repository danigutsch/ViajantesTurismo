namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>What one document route answered to a request sent by a route sweep.</summary>
/// <param name="Method">The HTTP method of the route.</param>
/// <param name="Pattern">The route pattern.</param>
/// <param name="StatusCode">The status code of the response.</param>
/// <param name="HasNoStoreHeaders">Whether the response carried the document no-store headers.</param>
/// <param name="Body">The text of the response body.</param>
internal sealed record DocumentRouteOutcome(string Method, string Pattern, HttpStatusCode StatusCode, bool HasNoStoreHeaders, string Body);
