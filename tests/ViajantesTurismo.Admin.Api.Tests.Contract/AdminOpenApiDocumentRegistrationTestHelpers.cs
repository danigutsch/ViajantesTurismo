using Microsoft.OpenApi;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Helpers for asserting OpenAPI document registration.</summary>
internal static class AdminOpenApiDocumentRegistrationTestHelpers
{
    /// <summary>Returns the multipart/form-data request schema of the POST operation at the path or throws if missing.</summary>
    public static OpenApiSchema GetMultipartSchema(OpenApiDocument document, string path)
    {
        var operations = document.Paths.TryGetValue(path, out var candidate) && candidate.Operations is not null
            ? candidate.Operations
            : throw new InvalidOperationException($"Expected OpenAPI path '{path}' to exist.");

        return !operations.TryGetValue(HttpMethod.Post, out var operation)
            ? throw new InvalidOperationException($"Expected POST operation for '{path}'.")
            : operation.RequestBody?.Content?["multipart/form-data"].Schema as OpenApiSchema
            ?? throw new InvalidOperationException($"Expected multipart schema for '{path}'.");
    }

    /// <summary>Returns the POST operation at the path, which the document must describe.</summary>
    public static OpenApiOperation GetPostOperation(OpenApiDocument document, string path)
    {
        var operations = document.Paths[path].Operations.ShouldNotBeNull();
        operations.TryGetValue(HttpMethod.Post, out var operation).ShouldBeTrue();
        return operation.ShouldNotBeNull();
    }

    /// <summary>Returns the parameters that the operation declares in a location, or none when it declares no parameters.</summary>
    public static IOpenApiParameter[] GetParametersIn(OpenApiOperation operation, ParameterLocation location) =>
        operation.Parameters?.Where(parameter => parameter.In == location).ToArray() ?? [];
}
