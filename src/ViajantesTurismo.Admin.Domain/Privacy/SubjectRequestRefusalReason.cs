namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Names the retention exception that refused an approved erasure.</summary>
public enum SubjectRequestRefusalReason
{
    /// <summary>A disposition hold restrains one of the subject's document lineages.</summary>
    DispositionHold = 0,

    /// <summary>A pending or confirmed booking still needs the customer's data for the trip.</summary>
    ActiveBooking = 1,
}
