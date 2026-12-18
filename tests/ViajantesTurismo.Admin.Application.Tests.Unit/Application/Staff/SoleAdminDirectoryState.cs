namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>The states of the staff directory in which one person with only the Admin role still acts alone.</summary>
public enum SoleAdminDirectoryState
{
    /// <summary>Nobody is registered yet; the first decision registers the acting Admin.</summary>
    NotRegistered,

    /// <summary>Only the initial member is registered.</summary>
    InitialMemberOnly,

    /// <summary>A second member who cannot act was registered and deactivated before the decision.</summary>
    SecondMemberDeactivated,

    /// <summary>An active Operator and an active Reader are registered next to the Admin; neither can approve, so neither counts.</summary>
    OperatorAndReaderRegistered
}
