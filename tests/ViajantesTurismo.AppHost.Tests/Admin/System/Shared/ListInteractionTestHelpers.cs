using Microsoft.Playwright;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Shared;

public static partial class ListInteractionTestHelpers
{
    public static async Task<(int CurrentPage, int TotalPages)> ReadPaginationState(ILocator paginationText)
    {
        ArgumentNullException.ThrowIfNull(paginationText);

        var text = await paginationText.InnerTextAsync();
        var match = PaginationStateRegex().Match(text);

        match.Success.ShouldBeTrue($"Expected pagination text in 'Page N of M' format, but found '{text}'.");

        return (int.Parse(match.Groups["current"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["total"].Value, CultureInfo.InvariantCulture));
    }

    public static async Task AssertVisibleCellTextsAreSorted(ILocator cells, bool descending)
    {
        ArgumentNullException.ThrowIfNull(cells);

        var visibleTexts = (await cells.AllInnerTextsAsync())
            .Select(text => text.Trim())
            .Where(text => text.Length > 0)
            .ToArray();

        var assertionTarget1 = visibleTexts.Length > 1;
        assertionTarget1.ShouldBeTrue("Expected at least two visible rows to verify sorting.");

        var sortedTexts = descending
            ? visibleTexts.OrderByDescending(text => text, StringComparer.OrdinalIgnoreCase).ToArray()
            : [.. visibleTexts.OrderBy(text => text, StringComparer.OrdinalIgnoreCase)];

        visibleTexts.ShouldBe(sortedTexts);
    }

    [GeneratedRegex(@"Page\s+(?<current>\d+)\s+of\s+(?<total>\d+)")]
    private static partial Regex PaginationStateRegex();
}
