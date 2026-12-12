namespace ViajantesTurismo.Resources;

/// <summary>Problem codes that the APIs return and the API clients read.</summary>
public static class ApiProblemCodes
{
    /// <summary>The problem-details extension member that carries the code.</summary>
    public const string ExtensionName = "code";

    /// <summary>The identifier the caller chose already names a record, so the create request is a repeat (409).</summary>
    public const string AlreadyCreated = "already_created";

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
