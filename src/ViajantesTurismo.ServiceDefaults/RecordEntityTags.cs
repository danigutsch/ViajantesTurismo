using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Results;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.ServiceDefaults;

/// <summary>Carries the version of a stored record in the <c>ETag</c> of a read and the <c>If-Match</c> of an edit, the same way in every API.</summary>
public static class RecordEntityTags
{
    /// <summary>Formats the strong entity tag of a version.</summary>
    /// <param name="version">The stored version of the record.</param>
    public static string Format(long version) => string.Create(CultureInfo.InvariantCulture, $"\"{version}\"");

    /// <summary>Reads which versions the caller accepts as the one it edited.</summary>
    /// <param name="request">The edit request.</param>
    /// <param name="isExpectedVersion">Returns whether the caller accepts a stored version.</param>
    /// <param name="problem">The 428 without <c>If-Match</c>, or the 400 for an unusable one.</param>
    public static bool TryReadIfMatch(
        HttpRequest request,
        [NotNullWhen(true)] out Func<long, bool>? isExpectedVersion,
        [NotNullWhen(false)] out ProblemHttpResult? problem)
    {
        ArgumentNullException.ThrowIfNull(request);

        isExpectedVersion = null;
        problem = null;
        if (!request.Headers.TryGetValue(HeaderNames.IfMatch, out var values))
        {
            problem = Required();
            return false;
        }

        if (!IfMatchCondition.TryParse(values, out var condition))
        {
            problem = PreconditionProblems.InvalidIfMatch(extensions: ProblemCode(ApiProblemCodes.InvalidIfMatch));
            return false;
        }

        isExpectedVersion = version => condition.Matches(Format(version));
        return true;
    }

    /// <summary>Reads which versions the caller accepts. Use it for a request that creates the record when none is stored.</summary>
    /// <param name="request">The request.</param>
    /// <param name="isExpectedVersion">Returns whether the caller accepts a stored version, or null without <c>If-Match</c>.</param>
    /// <param name="problem">The 400 for an unusable <c>If-Match</c>.</param>
    public static bool TryReadOptionalIfMatch(
        HttpRequest request,
        out Func<long, bool>? isExpectedVersion,
        [NotNullWhen(false)] out ProblemHttpResult? problem)
    {
        ArgumentNullException.ThrowIfNull(request);

        isExpectedVersion = null;
        problem = null;
        return !request.Headers.ContainsKey(HeaderNames.IfMatch) || TryReadIfMatch(request, out isExpectedVersion, out problem);
    }

    /// <summary>Creates the 428 of an edit without <c>If-Match</c>.</summary>
    public static ProblemHttpResult Required() => PreconditionProblems.Required(extensions: ProblemCode(ApiProblemCodes.PreconditionRequired));

    /// <summary>Returns whether an edit failed because the record is no longer the version that the caller edited.</summary>
    /// <param name="error">The error of the edit.</param>
    public static bool IsStale(ResultError? error) =>
        string.Equals(error?.Code, ResultErrorCodes.ConcurrencyConflict, StringComparison.Ordinal);

    /// <summary>Creates the 412 of an edit that is based on an earlier version.</summary>
    public static ProblemHttpResult Stale() => PreconditionProblems.Failed(extensions: ProblemCode(ApiProblemCodes.PreconditionFailed));

    private static KeyValuePair<string, object?>[] ProblemCode(string code) => [new(ApiProblemCodes.ExtensionName, code)];
}
