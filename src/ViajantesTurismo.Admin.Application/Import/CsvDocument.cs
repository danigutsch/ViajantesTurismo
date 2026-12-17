using SharedKernel.Results;
using SharedKernel.Tabular;

namespace ViajantesTurismo.Admin.Application.Import;

/// <summary>
/// Represents a parsed CSV document with required headers and data rows.
/// </summary>
public sealed class CsvDocument : IImportDocument
{
    private static readonly CsvParseOptions ParseOptions = new() { SkipBlankLines = false };

    private readonly SharedKernel.Tabular.CsvDocument document;
    private readonly IReadOnlyList<IImportRow> rows;

    private CsvDocument(SharedKernel.Tabular.CsvDocument document)
    {
        this.document = document;
        rows = [.. document.Rows.Select(row => (IImportRow)new CsvRow(row))];
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Headers => document.Headers;

    /// <summary>Gets the parsed tabular document.</summary>
    internal SharedKernel.Tabular.CsvDocument Tabular => document;

    /// <inheritdoc/>
    public IReadOnlyList<IImportRow> Rows => rows;

    /// <summary>
    /// Parses CSV content into a document with headers and rows.
    /// </summary>
    /// <param name="content">Full CSV content, where the first line is the header row.</param>
    /// <param name="requiredHeaderNames">Optional list of required headers that must exist in the CSV header row.</param>
    /// <returns>A parsed CSV document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="content"/> is null.</exception>
    public static Result<CsvDocument> Parse(string content, IReadOnlyList<string>? requiredHeaderNames = null)
    {
        var parsed = SharedKernel.Tabular.CsvDocument.Parse(content, requiredHeaderNames, ParseOptions);
        return parsed.IsSuccess
            ? Result.Ok(new CsvDocument(parsed.Value))
            : parsed.ConvertError<SharedKernel.Tabular.CsvDocument, CsvDocument>();
    }

    /// <summary>
    /// Parses UTF-8 encoded CSV bytes into a document without decoding the whole content to text first.
    /// </summary>
    /// <param name="utf8Content">Full UTF-8 CSV content, where the first line is the header row.</param>
    /// <param name="requiredHeaderNames">Optional list of required headers that must exist in the CSV header row.</param>
    /// <returns>A parsed CSV document, or the same failure that <see cref="Parse"/> reports for the decoded text.</returns>
    public static Result<CsvDocument> ParseUtf8(ReadOnlySpan<byte> utf8Content, IReadOnlyList<string>? requiredHeaderNames = null)
    {
        var parsed = SharedKernel.Tabular.CsvDocument.ParseUtf8(utf8Content, requiredHeaderNames, ParseOptions);
        return parsed.IsSuccess
            ? Result.Ok(new CsvDocument(parsed.Value))
            : parsed.ConvertError<SharedKernel.Tabular.CsvDocument, CsvDocument>();
    }

    /// <summary>
    /// Creates a <see cref="CsvDocument"/> from explicit headers and data rows.
    /// </summary>
    /// <param name="headers">The CSV header columns.</param>
    /// <param name="rows">The CSV data rows (excluding headers).</param>
    /// <returns>A new instance of CsvDocument containing headers and rows.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="headers"/> or <paramref name="rows"/> is null.
    /// </exception>
    public static Result<CsvDocument> Create(IReadOnlyList<string> headers, IReadOnlyList<CsvRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var created = SharedKernel.Tabular.CsvDocument.Create(headers, [.. rows.Select(row => row.Row)]);
        return created.IsSuccess
            ? Result.Ok(new CsvDocument(created.Value))
            : created.ConvertError<SharedKernel.Tabular.CsvDocument, CsvDocument>();
    }
}
