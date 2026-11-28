namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Names the retention exception that refused an approved erasure.</summary>
public enum SubjectRequestRefusalReason
{
    /// <summary>A disposition hold restrains one of the subject's document lineages.</summary>
    DispositionHold = 0,
}
