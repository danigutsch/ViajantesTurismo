namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Tours;

/// <summary>Assertions on the persisted state of a tour that was or was not retired.</summary>
internal static class TourRetirementStateShouldExtensions
{
    /// <summary>Asserts that the tour has no retirement, no retirement audit evidence and no retirement event staged for Catalog.</summary>
    public static void ShouldHaveNoRetirement(this TourRetirementState state)
    {
        state.Status.ShouldBeNull();
        state.Audits.ShouldBeEmpty();
        state.Events.ShouldBeEmpty();
    }
}
