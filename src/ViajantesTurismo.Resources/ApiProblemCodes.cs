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
}
