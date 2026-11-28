namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Names the Admin schema that holds data-subject request cases and their audit.</summary>
internal static class PrivacySchema
{
    /// <summary>The schema name.</summary>
    public const string Name = "privacy";

    /// <summary>The data-subject request case table.</summary>
    public const string SubjectRequestsTable = "subject_requests";

    /// <summary>The append-only data-subject request audit table.</summary>
    public const string SubjectRequestAuditTable = "subject_request_audit";
}
