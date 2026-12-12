using Microsoft.AspNetCore.Mvc;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Reads the members the API adds to a problem response.</summary>
internal static class ProblemDetailsExtensions
{
    /// <summary>Reads the machine-readable code of the problem, or null when it has none.</summary>
    public static string? ProblemCode(this ProblemDetails problem) =>
        problem.Extensions.TryGetValue(ApiProblemCodes.ExtensionName, out var code) ? code?.ToString() : null;
}
