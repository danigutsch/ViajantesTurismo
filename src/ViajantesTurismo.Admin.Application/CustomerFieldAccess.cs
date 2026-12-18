namespace ViajantesTurismo.Admin.Application;

/// <summary>Tells a customer query which customer fields the caller may read.</summary>
public enum CustomerFieldAccess
{
    /// <summary>The caller reads names only; contact details and other personal data are not read from the store.</summary>
    Masked,

    /// <summary>The caller reads every field of the customer summary.</summary>
    Full
}
