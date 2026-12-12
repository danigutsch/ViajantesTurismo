namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Ways a stored booking financial history can disagree between its protected state and its row.</summary>
public enum FinancialHistoryTamper
{
    /// <summary>The protected state no longer passes domain validation.</summary>
    InvalidState,

    /// <summary>The protected state names another booking.</summary>
    OtherBooking,

    /// <summary>The row claims another version than the protected state.</summary>
    RowAtOtherVersion,
}
