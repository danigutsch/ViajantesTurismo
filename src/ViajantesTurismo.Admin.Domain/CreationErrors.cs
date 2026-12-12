using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain;

/// <summary>Contains the error every create shares, whatever it creates.</summary>
public static class CreationErrors
{
    /// <summary>The detail of <see cref="AlreadyCreated"/>.</summary>
    public const string AlreadyCreatedDetail = "A record with this identifier already exists. Load it instead of creating it again.";

    /// <summary>Indicates that the identifier the caller chose already names a record, so the request is a repeat.</summary>
    public static Result AlreadyCreated() => Result.Conflict(detail: AlreadyCreatedDetail);
}
