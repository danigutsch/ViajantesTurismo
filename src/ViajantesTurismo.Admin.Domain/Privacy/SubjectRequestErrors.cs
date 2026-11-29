using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Creates expected data-subject request failures. Messages are fixed text and never echo a submitted value.</summary>
public static class SubjectRequestErrors
{
    /// <summary>Rejects an invalid request field.</summary>
    /// <param name="field">The affected field name.</param>
    /// <returns>A validation failure.</returns>
    public static Result Invalid(string field) =>
        Result.Invalid(detail: "The data-subject request is not valid.", field: field, message: "The value is not valid.");

    /// <summary>Returns a failure for an unknown case.</summary>
    /// <returns>A not-found failure.</returns>
    public static Result CaseNotFound() => Result.NotFound(detail: "The data-subject request was not found.");

    /// <summary>Returns a failure for a subject that is not a known customer.</summary>
    /// <returns>A not-found failure.</returns>
    public static Result SubjectNotFound() => Result.NotFound(detail: "The data subject was not found.");

    /// <summary>Rejects an action the case's current status does not allow.</summary>
    /// <returns>A conflict.</returns>
    public static Result StateConflict() => Result.Conflict(detail: "The data-subject request does not allow this action in its current status.");

    /// <summary>Rejects an action that belongs to the other kind of request.</summary>
    /// <returns>A conflict.</returns>
    public static Result WrongKind() => Result.Conflict(detail: "The data-subject request is of a different kind.");

    /// <summary>Rejects an approval by the requester, or by someone who is not an active staff member, while two or more are active.</summary>
    /// <returns>A conflict.</returns>
    public static Result IndependentApproverRequired() =>
        Result.Conflict(detail: "Two or more staff members are active. A different active member must approve this erasure.");
}
