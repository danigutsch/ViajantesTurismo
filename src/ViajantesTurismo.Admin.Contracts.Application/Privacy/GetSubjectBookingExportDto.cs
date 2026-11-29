namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>One booking that names the subject in an access export. Companion details, notes and financial records are withheld.</summary>
public sealed record GetSubjectBookingExportDto
{
    /// <summary>Gets the booking identifier.</summary>
    public required Guid BookingId
    {
        get; init;
    }

    /// <summary>Gets the booking status.</summary>
    public required string Status
    {
        get; init;
    }

    /// <summary>Gets the subject's role: <c>Principal</c> or <c>Companion</c>.</summary>
    public required string Role
    {
        get; init;
    }

    /// <summary>Gets whether staff notes, which can name other people, are held and withheld.</summary>
    public required bool NotesWithheld
    {
        get; init;
    }

    /// <summary>Gets whether payment and financial records are held; they are provided through the restricted case record.</summary>
    public required bool FinancialRecordsRestricted
    {
        get; init;
    }

}
