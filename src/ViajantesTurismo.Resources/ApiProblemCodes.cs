namespace ViajantesTurismo.Resources;

/// <summary>Problem codes that the APIs return and the API clients read.</summary>
public static class ApiProblemCodes
{
    /// <summary>The problem-details extension member that carries the code.</summary>
    public const string ExtensionName = "code";

    /// <summary>The identifier the caller chose already names a record, so the create request is a repeat (409).</summary>
    public const string AlreadyCreated = "already_created";

    /// <summary>Another public content entry uses the key of the save (409).</summary>
    public const string ContentKeyInUse = "content_key_in_use";

    /// <summary>The public content entry of the save is stored with another key, and an entry keeps its key (409).</summary>
    public const string ContentKeyCannotChange = "content_key_cannot_change";

    /// <summary>Another tour uses the public slug of the save (409).</summary>
    public const string TourSlugInUse = "tour_slug_in_use";

    /// <summary>Another command changed the record after this one read it, so nothing is stored (409).</summary>
    public const string ConcurrencyConflict = "concurrency_conflict";

    /// <summary>An edit of a stored record omitted <c>If-Match</c> (428).</summary>
    public const string PreconditionRequired = "precondition_required";

    /// <summary>The <c>If-Match</c> of an edit is not <c>*</c> or a list of entity tags (400).</summary>
    public const string InvalidIfMatch = "invalid_if_match";

    /// <summary>The <c>If-Match</c> of an edit names an earlier version of the record (412).</summary>
    public const string PreconditionFailed = "precondition_failed";
}
