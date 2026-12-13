namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>What the page does once the server saved a submitted form, also when only a retry confirms it.</summary>
/// <param name="SavedMessage">The outcome announced to staff.</param>
/// <param name="Clear">Empties the form, so a second click cannot record the same money movement again.</param>
internal sealed record SubmittedFinancialForm(string SavedMessage, Action Clear);
