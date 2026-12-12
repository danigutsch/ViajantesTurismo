namespace ViajantesTurismo.Resources;

/// <summary>Problem codes that the APIs return and the API clients read.</summary>
public static class ApiProblemCodes
{
    /// <summary>The problem-details extension member that carries the code.</summary>
    public const string ExtensionName = "code";

    /// <summary>The identifier the caller chose already names a record, so the create request is a repeat (409).</summary>
    public const string AlreadyCreated = "already_created";

    /// <summary>Another command changed the record after this one read it, so nothing is stored (409).</summary>
    public const string ConcurrencyConflict = "concurrency_conflict";

    /// <summary>An edit of a tour or a customer omitted <c>If-Match</c> (428).</summary>
    public const string PreconditionRequired = "precondition_required";

    /// <summary>The <c>If-Match</c> of an edit is not <c>*</c> or a list of entity tags (400).</summary>
    public const string InvalidIfMatch = "invalid_if_match";

    /// <summary>The <c>If-Match</c> of an edit names an earlier version of the record (412).</summary>
    public const string PreconditionFailed = "precondition_failed";

    /// <summary>The option of a sent request that holds the code of its conflict answer.</summary>
    public static HttpRequestOptionsKey<string> ConflictCode { get; } = new("ViajantesTurismo.ConflictCode");

    /// <summary>Returns whether the API answered the sent request with the already-created conflict.</summary>
    /// <param name="request">The sent request.</param>
    public static bool IsAlreadyCreated(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Options.TryGetValue(ConflictCode, out var code) && string.Equals(code, AlreadyCreated, StringComparison.Ordinal);
    }
}
