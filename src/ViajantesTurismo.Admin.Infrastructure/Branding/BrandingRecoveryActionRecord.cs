using ViajantesTurismo.Admin.Application.Branding;

namespace ViajantesTurismo.Admin.Infrastructure.Branding;

/// <summary>Append-only audit row for one accepted Admin recovery request, keyed by its request identifier.</summary>
internal sealed class BrandingRecoveryActionRecord
{
    private BrandingRecoveryActionRecord()
    {
    }

    /// <summary>Request identifier; primary key reused by retries.</summary>
    public Guid RequestId
    {
        get; private init;
    }

    /// <summary>The recovery action.</summary>
    public BrandingRecoveryActionKind Kind
    {
        get; private init;
    }

    /// <summary>Authenticated subject identifier of the Admin.</summary>
    public string ActorId { get; private init; } = string.Empty;

    /// <summary>Admin-supplied reason.</summary>
    public string Reason { get; private init; } = string.Empty;

    /// <summary>Incident reference of a reseed authorization.</summary>
    public string? IncidentReference
    {
        get; private init;
    }

    /// <summary>Epoch the Admin expected the projection to hold.</summary>
    public Guid? ExpectedEpoch
    {
        get; private init;
    }

    /// <summary>Revision the Admin expected the projection to hold.</summary>
    public long? ExpectedRevision
    {
        get; private init;
    }

    /// <summary>Authorized reseed envelope identity.</summary>
    public Guid? EventId
    {
        get; private init;
    }

    /// <summary>Source epoch the authorized reseed carries.</summary>
    public Guid? TargetEpoch
    {
        get; private init;
    }

    /// <summary>Source revision the authorized reseed carries.</summary>
    public long? TargetRevision
    {
        get; private init;
    }

    /// <summary>When the action was accepted.</summary>
    public DateTimeOffset OccurredAt
    {
        get; private init;
    }

    /// <summary>Creates a row from an accepted action.</summary>
    public static BrandingRecoveryActionRecord From(BrandingRecoveryAction action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return new BrandingRecoveryActionRecord
        {
            RequestId = action.RequestId,
            Kind = action.Kind,
            ActorId = action.ActorId,
            Reason = action.Reason,
            IncidentReference = action.IncidentReference,
            ExpectedEpoch = action.ExpectedEpoch,
            ExpectedRevision = action.ExpectedRevision,
            EventId = action.EventId,
            TargetEpoch = action.TargetEpoch,
            TargetRevision = action.TargetRevision,
            OccurredAt = action.OccurredAt
        };
    }

    /// <summary>Converts the row back to the accepted action.</summary>
    public BrandingRecoveryAction ToAction() => new(
        RequestId,
        Kind,
        ActorId,
        Reason,
        IncidentReference,
        ExpectedEpoch,
        ExpectedRevision,
        EventId,
        TargetEpoch,
        TargetRevision,
        OccurredAt);

    /// <inheritdoc />
    public override string ToString() => "BrandingRecoveryActionRecord [redacted]";
}
