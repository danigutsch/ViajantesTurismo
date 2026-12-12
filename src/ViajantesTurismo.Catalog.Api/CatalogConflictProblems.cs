using Microsoft.AspNetCore.Http.HttpResults;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api;

/// <summary>Maps Catalog conflicts to the API error contract.</summary>
internal static class CatalogConflictProblems
{
    /// <summary>Maps a conflict to a 409 problem whose <see cref="ApiProblemCodes"/> member tells a repeated create apart.</summary>
    internal static ProblemHttpResult ToConflict(ResultError error)
    {
        var code = Equals(error, CreationErrors.AlreadyCreated().ErrorDetails) ? ApiProblemCodes.AlreadyCreated : error.Code;
        return TypedResults.Problem(
            error.Detail,
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { [ApiProblemCodes.ExtensionName] = code });
    }
}
