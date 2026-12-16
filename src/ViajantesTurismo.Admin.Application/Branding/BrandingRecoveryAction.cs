using SharedKernel.Branding.Projection;
namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>
/// One accepted Admin recovery request. The actor is the authenticated subject identifier, never a name or e-mail
/// address.
/// </summary>
/// <param name="RequestId">The identifier the caller reuses when retrying the same request.</param>
/// <param name="Kind">The recovery action.</param>
/// <param name="ActorId">The authenticated subject identifier.</param>
/// <param name="Reason">The normalized reason.</param>
/// <param name="IncidentReference">The incident or backup reference of a reseed authorization.</param>
/// <param name="ExpectedEpoch">The epoch the Admin expected the projection to hold.</param>
/// <param name="ExpectedRevision">The revision the Admin expected the projection to hold.</param>
/// <param name="EventId">The authorized reseed envelope identity.</param>
/// <param name="TargetEpoch">The source epoch the authorized reseed carries.</param>
/// <param name="TargetRevision">The source revision the authorized reseed carries.</param>
/// <param name="OccurredAt">When the action was accepted.</param>
public sealed record BrandingRecoveryAction(
    Guid RequestId,
    BrandingRecoveryActionKind Kind,
    string ActorId,
    string Reason,
    string? IncidentReference,
    Guid? ExpectedEpoch,
    long? ExpectedRevision,
    Guid? EventId,
    Guid? TargetEpoch,
    long? TargetRevision,
    DateTimeOffset OccurredAt)
{
    /// <summary>Creates the audit of a request that fenced the projection.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <param name="actorId">The authenticated subject identifier.</param>
    /// <param name="reason">The normalized reason.</param>
    /// <param name="occurredAt">When the request was accepted.</param>
    /// <returns>The action.</returns>
    public static BrandingRecoveryAction Started(Guid requestId, string actorId, string reason, DateTimeOffset occurredAt) =>
        new(requestId, BrandingRecoveryActionKind.Begin, actorId, reason, null, null, null, null, null, null, occurredAt);

    /// <summary>Creates the audit of a request that authorized a reseed.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <param name="request">The normalized reseed request.</param>
    /// <param name="occurredAt">When the request was accepted.</param>
    /// <returns>The action.</returns>
    public static BrandingRecoveryAction ReseedAuthorized(Guid requestId, BrandingReseedRequest request, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new BrandingRecoveryAction(
            requestId,
            BrandingRecoveryActionKind.AuthorizeReseed,
            request.Actor,
            request.Reason,
            request.IncidentReference,
            request.ExpectedEpoch,
            request.ExpectedRevision,
            request.EventId,
            request.TargetEpoch,
            request.TargetRevision,
            occurredAt);
    }

    /// <summary>Gets whether a request repeats this accepted action exactly, whenever it arrives.</summary>
    /// <param name="request">The incoming request with the same identifier.</param>
    /// <returns><see langword="true" /> when the actor and every requested value match.</returns>
    public bool IsRepeatedBy(BrandingRecoveryAction request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sameInstant = request with
        {
            OccurredAt = OccurredAt
        };
        return Equals(sameInstant);
    }

    /// <inheritdoc />
    public override string ToString() => "BrandingRecoveryAction [redacted]";
}
