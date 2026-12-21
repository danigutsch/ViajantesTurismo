using ViajantesTurismo.Catalog.Application.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Assertions on the outcome of a media object reconciliation.</summary>
internal static class MediaReconciliationShouldExtensions
{
    /// <summary>Asserts that the report found the orphan and neither deleted it nor failed to delete anything.</summary>
    internal static void ShouldHaveKeptOrphan(this MediaObjectReconciliationReport report, string objectKey)
    {
        report.OrphanObjectKeys.ShouldContain(objectKey);
        report.DeletedOrphanObjectKeys.ShouldBeEmpty();
        report.FailedDeleteObjectKeys.ShouldBeEmpty();
    }

    /// <summary>Asserts that the report found the orphan and deleted it without any failed delete.</summary>
    internal static void ShouldHaveDeletedOrphan(this MediaObjectReconciliationReport report, string objectKey)
    {
        report.OrphanObjectKeys.ShouldContain(objectKey);
        report.DeletedOrphanObjectKeys.ShouldContain(objectKey);
        report.FailedDeleteObjectKeys.ShouldBeEmpty();
    }
}
