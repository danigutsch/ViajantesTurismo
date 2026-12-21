using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Brings the tour form to the state in which an earlier version is saved and later changes are not.</summary>
internal static class TourRepeatedCreateActions
{
    /// <summary>Submits the tour once; the API saves it and the reply is lost.</summary>
    public static async Task LoseReply(IRenderedComponent<Add> cut, LostReplyAdminApi api)
    {
        api.LosesNextReply = true;
        await CreateFormActions.SubmitTour(cut);
    }

    /// <summary>Loses the reply to the first submit, changes the name, and submits again.</summary>
    public static async Task ReachNotSavedYet(IRenderedComponent<Add> cut, LostReplyAdminApi api)
    {
        await LoseReply(cut, api);
        await cut.Find("#name").ChangeAsync("Cuba by bicycle");
        await cut.Find("form").SubmitAsync();
    }
}
