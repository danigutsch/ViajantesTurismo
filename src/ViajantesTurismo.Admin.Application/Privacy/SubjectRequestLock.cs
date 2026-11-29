namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Names the transaction lock that serializes every change to one data-subject request case.</summary>
public static class SubjectRequestLock
{
    private const string Prefix = "privacy-subject-request:";

    /// <summary>Returns the lock of a case.</summary>
    /// <param name="caseId">The case identifier.</param>
    /// <returns>The lock name.</returns>
    public static string For(Guid caseId) => string.Concat(Prefix, caseId.ToString("N"));
}
