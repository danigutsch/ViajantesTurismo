using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Application.Import;

namespace ViajantesTurismo.Admin.Application.Customers.Import;

/// <summary>The decisions staff made about conflicting rows, for the import and for its summary.</summary>
internal sealed class CustomerImportDecisions
{
    private readonly Dictionary<string, ConflictResolution> _byEmail = new(StringComparer.Ordinal);
    private readonly HashSet<string> _repeatedEmails = new(StringComparer.Ordinal);

    /// <summary>Reads the submitted decisions. Anything other than overwriting or merging keeps the other customer.</summary>
    /// <param name="document">The imported document.</param>
    /// <param name="submitted">The submitted decisions keyed by email, if any.</param>
    public CustomerImportDecisions(IImportDocument document, IReadOnlyDictionary<string, string>? submitted)
    {
        ArgumentNullException.ThrowIfNull(document);

        foreach (var (email, decision) in submitted ?? new Dictionary<string, string>())
        {
            if (StringSanitizer.TryNormalizeKey(email, out var key))
            {
                _byEmail[key] = decision.Equals("overwrite", StringComparison.OrdinalIgnoreCase) || decision.Equals("mixed", StringComparison.OrdinalIgnoreCase)
                    ? ConflictResolution.Overwrite
                    : ConflictResolution.Keep;
            }
        }

        foreach (var lineNumber in DuplicateDetector.FindDuplicateEmailLineNumbers(document))
        {
            if (document.Rows[lineNumber - 2].TryGetByHeader(document.Headers, ImportHeaders.Email, out var email)
                && email is not null
                && StringSanitizer.TryNormalizeKey(email, out var key))
            {
                _repeatedEmails.Add(key);
            }
        }
    }

    /// <summary>Finds the decision about a row whose email a stored customer has.</summary>
    /// <param name="email">The email of the row.</param>
    /// <returns>The decision, or <see langword="null" /> when staff made none.</returns>
    public ConflictResolution? Find(string email) =>
        StringSanitizer.TryNormalizeKey(email, out var key) && _byEmail.TryGetValue(key, out var resolution) ? resolution : null;

    /// <summary>Returns whether a row with a new email is left out, because staff kept an earlier row with the same name.</summary>
    /// <remarks>When the file repeats a new email, the kept customer is its first row, so that row is still imported.</remarks>
    /// <param name="email">The email of a row that no stored customer has.</param>
    /// <returns><see langword="true" /> when the row is not imported.</returns>
    public bool SkipsNewCustomer(string email) =>
        Find(email) is ConflictResolution.Keep && StringSanitizer.TryNormalizeKey(email, out var key) && !_repeatedEmails.Contains(key);
}
