namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Defines the persisted limits of data-subject request cases.</summary>
public static class SubjectRequestLimits
{
    /// <summary>The maximum length of an authenticated opaque actor identifier.</summary>
    public const int MaxActorIdLength = 128;

    /// <summary>The maximum length of an opaque case, evidence or reason code.</summary>
    public const int MaxCodeLength = 128;

    /// <summary>The maximum length of a persisted enumeration name.</summary>
    public const int MaxEnumNameLength = 32;
}
