using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>Reads whether payment completions currently need a second, distinct active staff member.</summary>
internal static class PaymentStaffing
{
    /// <summary>Describes the active staff count an approval recorded, or nothing when none was recorded.</summary>
    /// <param name="activeStaffCount">The recorded count.</param>
    /// <returns>The description.</returns>
    public static string Describe(int? activeStaffCount) => activeStaffCount switch
    {
        null => string.Empty,
        1 => "with 1 active staff member",
        _ => $"with {activeStaffCount} active staff members",
    };

    /// <summary>
    /// Reads the directory. When it cannot be read, the pages offer no independent review and show a notice instead;
    /// the Admin API still enforces the two-person rule on every completion.
    /// </summary>
    /// <param name="staff">The staff directory client.</param>
    /// <returns>The staffing state the pages render.</returns>
    public static async Task<PaymentStaffingState> Read(IStaffDirectoryApiClient staff)
    {
        ArgumentNullException.ThrowIfNull(staff);
        try
        {
            var outcome = await staff.Read(CancellationToken.None);
            return outcome switch
            {
                { Kind: HttpOutcomeKind.Succeeded, Value.RequiresSecondPerson: true } => PaymentStaffingState.SecondPersonRequired,
                { Kind: HttpOutcomeKind.Succeeded, Value: not null } => PaymentStaffingState.SoleMember,
                _ => PaymentStaffingState.Unavailable,
            };
        }
        catch (UserTokenUnavailableException)
        {
            return PaymentStaffingState.Unavailable;
        }
        catch (HttpRequestException)
        {
            return PaymentStaffingState.Unavailable;
        }
    }
}
