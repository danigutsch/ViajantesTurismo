using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Assertions on the workflow state of the customer import.</summary>
internal static class ImportCustomersWorkflowStateShouldExtensions
{
    /// <summary>Asserts the state holds no preview rows, conflict states, result or error.</summary>
    public static void ShouldHoldNoPreviewConflictsResultOrError(this ImportCustomersWorkflowState state)
    {
        state.PreviewRows.ShouldBeEmpty();
        state.ConflictStates.ShouldBeEmpty();
        state.Result.ShouldBeNull();
        state.Error.ShouldBeNull();
        state.ValidationError.ShouldBeNull();
    }
}
