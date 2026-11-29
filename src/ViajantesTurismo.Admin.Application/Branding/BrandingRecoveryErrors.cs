using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Typed refusals of Admin Branding recovery requests.</summary>
public static class BrandingRecoveryErrors
{
    /// <summary>The request lacks a confirmation, request identifier, bounded text or authenticated subject.</summary>
    /// <returns>An invalid result.</returns>
    public static Result InvalidRequest() => Result.Invalid(
        detail: "A recovery request needs a confirmation, a request ID, a bounded reason and, for a reseed, an incident reference.",
        field: "brandingRecovery",
        message: "The Branding recovery request is not valid.");

    /// <summary>The request identifier already belongs to a different accepted request.</summary>
    /// <returns>A conflict result.</returns>
    public static Result RequestIdInUse() => Result.Conflict(detail: "This Branding recovery request ID is already in use.");
}
