namespace ViajantesTurismo.Management.Web.Components.Pages.Operations;

/// <summary>Parses optional exact identifiers entered in Operations search forms.</summary>
internal static class OperationsSearchInput
{
    /// <summary>Reads an optional workflow identifier in the canonical hyphenated format.</summary>
    /// <param name="text">The entered text.</param>
    /// <param name="workflow">The parsed identifier, or <see langword="null" /> when the field is blank.</param>
    /// <returns><see langword="false" /> when the text is neither blank nor a nonempty canonical identifier.</returns>
    internal static bool TryReadWorkflow(string? text, out Guid? workflow)
    {
        workflow = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!Guid.TryParseExact(text.Trim(), "D", out var parsed) || parsed == Guid.Empty)
        {
            return false;
        }

        workflow = parsed;
        return true;
    }
}
