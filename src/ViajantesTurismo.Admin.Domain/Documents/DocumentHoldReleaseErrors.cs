using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Creates expected hold release request failures. Messages are fixed text and never echo a request value.</summary>
public static class DocumentHoldReleaseErrors
{
    /// <summary>Rejects an invalid release request field.</summary>
    /// <param name="field">The affected field name.</param>
    /// <returns>A validation failure.</returns>
    public static Result Invalid(string field) =>
        Result.Invalid(detail: "The hold release request is not valid.", field: field, message: "The value is not valid.");

    /// <summary>Rejects an approval by the proposer, or by someone who is not an active staff member, while two or more are active.</summary>
    /// <returns>A conflict.</returns>
    public static Result IndependentApproverRequired() =>
        Result.Conflict(detail: "Two or more staff members are active. A different active member must approve this release.");

    /// <summary>Rejects an approval or a withdrawal of a release request that is already decided.</summary>
    /// <returns>A conflict.</returns>
    public static Result AlreadyDecided() => Result.Conflict(detail: "The hold release request was already decided.");
}
