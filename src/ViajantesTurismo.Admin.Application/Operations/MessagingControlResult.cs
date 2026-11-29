using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Operations;

/// <summary>The value produced by an accepted messaging control.</summary>
/// <param name="Body">The stored body for a body read.</param>
/// <param name="Export">The metadata-only export for a diagnostics export.</param>
public sealed record MessagingControlResult(MessagingBodyDto? Body, MessagingDiagnosticsExportDto? Export)
{
    /// <summary>Gets the result of a control that returns no value.</summary>
    public static MessagingControlResult Completed
    {
        get;
    } = new(null, null);

    /// <summary>Creates the result of an accepted body read.</summary>
    public static MessagingControlResult WithBody(MessagingBodyDto body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new MessagingControlResult(body, null);
    }

    /// <summary>Creates the result of an accepted diagnostics export.</summary>
    public static MessagingControlResult WithExport(MessagingDiagnosticsExportDto export)
    {
        ArgumentNullException.ThrowIfNull(export);
        return new MessagingControlResult(null, export);
    }

    /// <inheritdoc />
    public override string ToString() => "MessagingControlResult [redacted]";
}
