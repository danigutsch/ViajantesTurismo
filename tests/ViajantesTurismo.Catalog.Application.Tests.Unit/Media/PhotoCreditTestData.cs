using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Builds photo credits in a requested review state.</summary>
internal static class PhotoCreditTestData
{
    /// <summary>Creates reviewed credit fields, with an optional override per field.</summary>
    public static PhotoCreditFields Fields(
        string creatorName = "Ana Silva",
        string? workTitle = "Sunrise over Serra",
        string? sourceUrl = "https://archive.example.org/photos/serra",
        ContentLicenseKind license = ContentLicenseKind.CcBy,
        string? licenseTermsUrl = "https://creativecommons.org/licenses/by/4.0/") =>
        new(creatorName, ContentCreditEntityKind.Person, workTitle, Url(sourceUrl), license, Url(licenseTermsUrl));

    /// <summary>Records, approves and publishes a credit for a new image.</summary>
    public static PhotoCredit Published(PhotoCreditFields fields)
    {
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), fields).Value;
        credit.Approve();
        credit.Publish();
        return credit;
    }

    /// <summary>Creates a credit that has reached the requested status.</summary>
    public static PhotoCredit InStatus(PhotoCreditStatus status)
    {
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), Fields()).Value;
        if (status is PhotoCreditStatus.Approved or PhotoCreditStatus.Published)
        {
            credit.Approve();
        }

        if (status is PhotoCreditStatus.Published)
        {
            credit.Publish();
        }

        if (status is PhotoCreditStatus.Withdrawn)
        {
            credit.Withdraw();
        }

        return credit;
    }

    /// <summary>Creates the audit record of an administrator change to the credit.</summary>
    public static PhotoCreditAuditRecord Audit(PhotoCredit credit, PhotoCreditOperation operation, DateTimeOffset occurredAt) =>
        PhotoCreditAuditRecord.Create(credit.ImageId, operation, "sole-admin", occurredAt).Value;

    /// <summary>Applies a review transition to the credit.</summary>
    public static Result Apply(PhotoCredit credit, PhotoCreditOperation operation) => operation switch
    {
        PhotoCreditOperation.Approve => credit.Approve(),
        PhotoCreditOperation.Publish => credit.Publish(),
        PhotoCreditOperation.Withdraw => credit.Withdraw(),
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Only review transitions apply to an existing credit."),
    };

    /// <summary>Restores an address without validation, so the domain checks it.</summary>
    private static WebUrl? Url(string? value) => value is null ? null : WebUrl.Restore(value);
}
