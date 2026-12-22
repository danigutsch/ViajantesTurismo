using ViajantesTurismo.Management.Web.Components.Pages.Staff;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;

/// <summary>Assertions on the staff directory page.</summary>
internal static class StaffDirectoryShouldExtensions
{
    /// <summary>Waits until the alert shows exactly this message.</summary>
    public static void ShouldEventuallyAlert(this IRenderedComponent<StaffDirectory> page, string message) =>
        page.WaitForAssertion(() => page.Find("[role=alert]").TextContent.ShouldBe(message));

    /// <summary>Waits until the directory counts one active Admin and says that the sole Admin completes second-person controls.</summary>
    public static void ShouldEventuallyShowTheSoleAdmin(this IRenderedComponent<StaffDirectory> page)
    {
        page.ShouldEventuallyCount("1 active Admin");
        page.Find("[data-active-count]").TextContent.ShouldContain("completed by the sole Admin", StringComparison.Ordinal);
    }

    /// <summary>Asserts that the alert asks for the Admin role to be confirmed at the identity provider.</summary>
    public static void ShouldAlertToConfirmTheAdminRole(this IRenderedComponent<StaffDirectory> page) =>
        page.Find("[role=alert]").TextContent.ShouldBe("Confirm that the person holds the Admin role at the identity provider.");

    /// <summary>Waits until the directory counts this number of active Admins, as written on the page.</summary>
    public static void ShouldEventuallyCount(this IRenderedComponent<StaffDirectory> page, string activeAdmins) =>
        page.WaitForAssertion(() => page.Find("[data-active-count]").TextContent.ShouldContain(activeAdmins, StringComparison.Ordinal));
}
