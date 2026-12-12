using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>Builds the conflict outcomes that the API clients return.</summary>
internal static class ConflictOutcomes
{
    /// <summary>Returns a conflict with the problem code.</summary>
    /// <param name="code">The problem code.</param>
    public static HttpOutcome Create(string code) => new()
    {
        Kind = HttpOutcomeKind.Conflict,
        StatusCode = HttpStatusCode.Conflict,
        ProblemCode = code
    };
}
