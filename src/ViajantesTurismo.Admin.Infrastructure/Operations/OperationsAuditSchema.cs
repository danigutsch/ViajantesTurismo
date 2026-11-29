namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Names the Admin schema that holds the private, append-only operations audits.</summary>
internal static class OperationsAuditSchema
{
    /// <summary>The PostgreSQL schema for operations audits.</summary>
    internal const string Name = "operations";

    /// <summary>The table that records accepted messaging controls.</summary>
    internal const string MessagingControlTable = "messaging_control_audit";
}
