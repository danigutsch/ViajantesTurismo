using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain;

/// <summary>Contains the error every create shares, whatever it creates.</summary>
public static class CreationErrors
{
    /// <summary>Indicates that the identifier the caller chose already names a record, so the request is a repeat.</summary>
    /// <returns>A conflict with a code of its own, so the caller can tell a repeat from any other conflict.</returns>
    public static Result AlreadyCreated() => Result.Conflict(
        detail: "A record with this identifier already exists. Load it instead of creating it again.",
        code: "already_created");
}
