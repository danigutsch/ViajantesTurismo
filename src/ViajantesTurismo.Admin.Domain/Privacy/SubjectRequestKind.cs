namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Names the right a data subject exercises through a request case.</summary>
public enum SubjectRequestKind
{
    /// <summary>The subject asks for a copy of the personal data the company holds about them.</summary>
    Access = 0,

    /// <summary>The subject asks for their personal data to be erased.</summary>
    Erasure = 1,
}
