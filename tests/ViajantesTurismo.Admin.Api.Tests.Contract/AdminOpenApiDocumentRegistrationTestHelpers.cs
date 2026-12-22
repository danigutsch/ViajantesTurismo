using Microsoft.OpenApi;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Helpers for reading OpenAPI document registration.</summary>
internal static class AdminOpenApiDocumentRegistrationTestHelpers
{
    /// <summary>Returns the parameters that the operation declares in a location, or none when it declares no parameters.</summary>
    public static IOpenApiParameter[] GetParametersIn(OpenApiOperation operation, ParameterLocation location) =>
        operation.Parameters?.Where(parameter => parameter.In == location).ToArray() ?? [];
}
