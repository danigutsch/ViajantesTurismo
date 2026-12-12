namespace ViajantesTurismo.Resources;

/// <summary>Problem codes that the APIs return and the management client reads.</summary>
public static class ApiProblemCodes
{
    /// <summary>The problem-details extension member that carries the code.</summary>
    public const string ExtensionName = "code";

    /// <summary>The identifier the caller chose already names a record, so the create request is a repeat (409).</summary>
    public const string AlreadyCreated = "already_created";
}
