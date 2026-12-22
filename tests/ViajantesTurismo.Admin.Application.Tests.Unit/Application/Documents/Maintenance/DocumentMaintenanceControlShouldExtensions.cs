using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Maintenance;

/// <summary>Names what a control handler outcome must leave in the recording store.</summary>
internal static class DocumentMaintenanceControlShouldExtensions
{
    /// <summary>Asserts that the control was rejected as invalid and never reached the store.</summary>
    public static void ShouldBeInvalidWithoutApplying(this Result result, RecordingDocumentMaintenanceControlStore store)
    {
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    /// <summary>Asserts that the control succeeded and reached the store once, or failed and never reached it.</summary>
    public static void ShouldBeAppliedOnlyWhenAccepted(this Result result, RecordingDocumentMaintenanceControlStore store, bool accepted)
    {
        result.IsSuccess.ShouldBe(accepted);
        store.Applied.Count.ShouldBe(accepted ? 1 : 0);
    }
}
