namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>Defines the account types that a US bank transfer names.</summary>
public enum UsAccountType
{
    /// <summary>No account type selected.</summary>
    None = 0,
    /// <summary>Checking account.</summary>
    Checking = 1,
    /// <summary>Savings account.</summary>
    Savings = 2,
}
