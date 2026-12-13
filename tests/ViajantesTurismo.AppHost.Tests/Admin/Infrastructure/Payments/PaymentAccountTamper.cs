namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Ways a stored payment account can disagree between its protected state and its row.</summary>
public enum PaymentAccountTamper
{
    /// <summary>The protected state no longer passes domain validation.</summary>
    InvalidState,

    /// <summary>The protected state names another account.</summary>
    OtherAccount,

    /// <summary>The row claims another version than the protected state.</summary>
    RowAtOtherVersion,

    /// <summary>The row claims another recipient revision than the protected state.</summary>
    RowAtOtherRevision,

    /// <summary>The row claims another status than the protected state.</summary>
    RowWithOtherStatus,
}
