using SharedKernel.InputNormalization;
using SharedKernel.Tabular;

namespace ViajantesTurismo.Admin.Application.Import;

/// <summary>
/// Detects duplicate entries inside a document.
/// </summary>
public static class DuplicateDetector
{
    /// <summary>
    /// Returns the rows that duplicate the email of an earlier row.
    /// </summary>
    /// <param name="document">Document containing headers and rows.</param>
    /// <returns>The duplicate rows, each with its physical line and its index in the document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    public static IReadOnlyList<DuplicateRow> FindDuplicateEmailRows(CsvDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var headers = document.Headers;
        return DuplicateRowScanner.FindDuplicates(document.Tabular, row =>
            row.TryGetByHeader(headers, ImportHeaders.Email, out var email) && !string.IsNullOrWhiteSpace(email)
            && StringSanitizer.TryNormalizeKey(email, out var normalizedEmail)
                ? normalizedEmail
                : null);
    }

    /// <summary>
    /// Returns the rows that duplicate the name of an earlier row.
    /// </summary>
    /// <param name="document">Document containing headers and rows.</param>
    /// <returns>The duplicate rows, each with its physical line and its index in the document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    public static IReadOnlyList<DuplicateRow> FindDuplicateNameRows(CsvDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var headers = document.Headers;
        return DuplicateRowScanner.FindDuplicates(document.Tabular, row =>
        {
            if (!row.TryGetByHeader(headers, ImportHeaders.FirstName, out var firstName)
                || !row.TryGetByHeader(headers, ImportHeaders.LastName, out var lastName)
                || string.IsNullOrWhiteSpace(firstName)
                || string.IsNullOrWhiteSpace(lastName))
            {
                return null;
            }

            var fullName = $"{firstName} {lastName}";
            return StringSanitizer.TrySanitize(fullName, out _) ? StringSanitizer.NormalizeKeyRemovingDiacritics(fullName) : null;
        });
    }
}
