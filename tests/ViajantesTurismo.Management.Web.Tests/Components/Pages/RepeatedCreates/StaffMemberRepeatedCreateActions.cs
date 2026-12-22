using ViajantesTurismo.Management.Web.Components.Pages.Staff;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Adds a staff member whose reply is lost.</summary>
internal static class StaffMemberRepeatedCreateActions
{
    /// <summary>Types Bruno into the form and sends him once; the API saves him and the reply is lost.</summary>
    public static async Task LoseReply(IRenderedComponent<StaffDirectory> cut, LostReplyAdminApi api)
    {
        await cut.WaitForElement("#staff-subject").ChangeAsync("staff-0002");
        await cut.Find("#staff-name").ChangeAsync("Bruno");
        api.LosesNextReply = true;
        await cut.Find("form").SubmitAsync();
    }
}
