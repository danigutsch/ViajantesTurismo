using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Named duplicate-resolution states of one imported email.</summary>
internal static class ImportConflictStates
{
    /// <summary>The email is resolved to keep the existing customer.</summary>
    public static ImportCustomerConflictState Keeping(string email) => Deciding(email, "keep");

    /// <summary>The email is resolved to overwrite the existing customer.</summary>
    public static ImportCustomerConflictState Overwriting(string email) => Deciding(email, "overwrite");

    /// <summary>The email is resolved to take each field from the file or from the existing customer.</summary>
    public static ImportCustomerConflictState Mixing(string email) => Deciding(email, "mixed");

    private static ImportCustomerConflictState Deciding(string email, string decision)
    {
        var state = new ImportCustomerConflictState(email, null, null);
        state.SetDecision(decision, CustomerImportHeaderMatcher.Fields);
        return state;
    }
}
