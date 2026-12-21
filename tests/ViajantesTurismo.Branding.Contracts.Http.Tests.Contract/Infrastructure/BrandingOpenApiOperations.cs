using System.Text.Json.Nodes;

namespace ViajantesTurismo.Branding.Contracts.Http.Tests.Contract.Infrastructure;

/// <summary>Finds one operation of a canonical Branding OpenAPI document and states what its published contract must contain.</summary>
internal static class BrandingOpenApiOperations
{
    /// <summary>Finds an operation in a canonical snapshot; fails when the document does not publish it.</summary>
    /// <param name="snapshotName">The canonical snapshot, such as <c>branding</c>.</param>
    /// <param name="path">The route template.</param>
    /// <param name="verb">The lowercase HTTP method.</param>
    public static JsonObject Find(string snapshotName, string path, string verb)
    {
        var document = BrandingOpenApiArtifactDriftGuard.CreateSnapshotSet().GetCanonicalSnapshot(snapshotName).AsObject();
        return document["paths"].ShouldNotBeNull().AsObject()
            [path].ShouldNotBeNull().AsObject()
            [verb].ShouldNotBeNull().AsObject();
    }

    /// <summary>Gets the response status codes the operation publishes, in ordinal order.</summary>
    public static string[] ResponseStatuses(this JsonObject operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        return [.. operation["responses"].ShouldNotBeNull().AsObject()
            .Select(response => response.Key).Order(StringComparer.Ordinal)];
    }

    /// <summary>Asserts that the operation publishes an <c>If-Match</c> parameter.</summary>
    public static void ShouldRequireIfMatch(this JsonObject operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        operation["parameters"].ShouldNotBeNull().AsArray()
            .ShouldContain(parameter => parameter != null && parameter["name"] != null && parameter["name"]?.GetValue<string>() == "If-Match");
    }
}
