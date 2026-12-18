using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Creates expected staff directory failures. Messages are fixed text and never echo a submitted value.</summary>
public static class StaffErrors
{
    /// <summary>Rejects an invalid staff directory field.</summary>
    /// <param name="field">The affected field name.</param>
    /// <returns>A validation failure.</returns>
    public static Result Invalid(string field) =>
        Result.Invalid(detail: "The staff member is not valid.", field: field, message: "Review the staff member information.");

    /// <summary>Rejects a subject that is already registered, active or not.</summary>
    /// <returns>A conflict.</returns>
    public static Result AlreadyRegistered() => Result.Conflict(detail: "This subject is already registered in the staff directory.");

    /// <summary>Returns a failure for an unknown staff member.</summary>
    /// <returns>A not-found failure.</returns>
    public static Result MemberNotFound() => Result.NotFound(detail: "Staff member was not found.");

    /// <summary>Rejects deactivating a member that is already inactive.</summary>
    /// <returns>A conflict.</returns>
    public static Result AlreadyInactive() => Result.Conflict(detail: "The staff member is already inactive.");

    /// <summary>Rejects deactivating or demoting the only active Admin, which would leave nobody to approve and manage the company.</summary>
    /// <returns>A conflict.</returns>
    public static Result LastActiveAdmin() => Result.Conflict(detail: "The last active Admin cannot be deactivated or lose the Admin role.");

    /// <summary>Rejects changing the role of a member who is inactive.</summary>
    /// <returns>A conflict.</returns>
    public static Result MemberInactive() => Result.Conflict(detail: "The role of an inactive staff member cannot change.");

    /// <summary>Rejects a role change to the role the member already holds.</summary>
    /// <returns>A conflict.</returns>
    public static Result RoleUnchanged() => Result.Conflict(detail: "The staff member already has this role.");

    /// <summary>Rejects giving the Admin role without the confirmation that the person holds it at the identity provider.</summary>
    /// <returns>A validation failure.</returns>
    public static Result RoleNotConfirmed() =>
        Result.Invalid(detail: "The Admin role must be confirmed at the identity provider.", field: "roleConfirmed", message: "Confirm that the person holds the Admin role at the identity provider.");
}
