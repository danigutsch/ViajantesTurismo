using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Builds photo credits in a requested review state.</summary>
internal static class PhotoCreditTestData
{
    /// <summary>Creates reviewed credit fields, with an optional override per field.</summary>
    public static ContentCreditFields Fields(
        string creatorName = "Ana Silva",
        string? workTitle = "Sunrise over Serra",
        string? sourceUrl = "https://archive.example.org/photos/serra",
        ContentLicenseKind license = ContentLicenseKind.CcBy,
        string? licenseTermsUrl = "https://creativecommons.org/licenses/by/4.0/") =>
        new(creatorName, ContentCreditEntityKind.Person, workTitle, Url(sourceUrl), license, Url(licenseTermsUrl));

    /// <summary>Records, approves and publishes a credit for a new image.</summary>
    public static ContentCredit Published(ContentCreditFields fields)
    {
        var credit = ContentCredit.Record(Guid.CreateVersion7(), fields).Value;
        credit.Approve();
        credit.Publish();
        return credit;
    }

    /// <summary>Creates a credit that has reached the requested status.</summary>
    public static ContentCredit InStatus(ContentCreditStatus status)
    {
        var credit = ContentCredit.Record(Guid.CreateVersion7(), Fields()).Value;
        if (status is ContentCreditStatus.Approved or ContentCreditStatus.Published)
        {
            credit.Approve();
        }

        if (status is ContentCreditStatus.Published)
        {
            credit.Publish();
        }

        if (status is ContentCreditStatus.Withdrawn)
        {
            credit.Withdraw();
        }

        return credit;
    }

    /// <summary>Creates the audit record of an administrator change to the credit.</summary>
    public static ContentCreditAuditRecord Audit(ContentCredit credit, ContentCreditOperation operation, DateTimeOffset occurredAt) =>
        ContentCreditAuditRecord.Create(credit.SubjectId, operation, "sole-admin", occurredAt).Value;

    /// <summary>Applies a review transition to the credit.</summary>
    public static Result Apply(ContentCredit credit, ContentCreditOperation operation) => operation switch
    {
        ContentCreditOperation.Approve => credit.Approve(),
        ContentCreditOperation.Publish => credit.Publish(),
        ContentCreditOperation.Withdraw => credit.Withdraw(),
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Only review transitions apply to an existing credit."),
    };

    /// <summary>Restores an address without validation, so the domain checks it.</summary>
    private static WebUrl? Url(string? value) => value is null ? null : WebUrl.Restore(value);
}
