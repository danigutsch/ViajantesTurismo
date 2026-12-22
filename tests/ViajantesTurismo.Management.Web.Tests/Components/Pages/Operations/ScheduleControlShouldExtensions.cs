using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Assertions on the schedule controls.</summary>
internal static class ScheduleControlShouldExtensions
{
    /// <summary>Asserts that the session is told control is unavailable and no schedule control remains.</summary>
    public static void ShouldHaveWithdrawnControls(this IRenderedComponent<DocumentMaintenanceSchedulePanel> panel)
    {
        panel.Find("[role='alert']").TextContent.ShouldBe("Schedule control is unavailable for this session.");
        panel.FindAll("section[aria-label='Durable schedule'] button").ShouldBeEmpty();
    }
}
