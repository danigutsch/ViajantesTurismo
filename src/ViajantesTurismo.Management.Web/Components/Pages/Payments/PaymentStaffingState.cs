namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>What the payment pages know about the active staff when they decide whether to offer independent review.</summary>
internal enum PaymentStaffingState
{
    /// <summary>The directory could not be read, so the pages do not know whether a second person is required.</summary>
    Unavailable,

    /// <summary>One active member completes payment records alone.</summary>
    SoleMember,

    /// <summary>Two or more members are active, so a different active member must take part.</summary>
    SecondPersonRequired,
}
