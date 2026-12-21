using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Brings the customer wizard to the state in which an earlier version is saved and later changes are not.</summary>
internal static class CustomerRepeatedCreateActions
{
    /// <summary>Sends the customer once; the API saves it and the reply is lost.</summary>
    public static async Task LoseReply(IRenderedComponent<Review> cut, LostReplyAdminApi api)
    {
        api.LosesNextReply = true;
        await cut.Find("button:contains('Create Customer')").ClickAsync();
    }

    /// <summary>Loses the reply to the first submit, changes the national ID, and submits again.</summary>
    public static async Task ReachNotSavedYet(IRenderedComponent<Review> cut, CustomerCreationState state, LostReplyAdminApi api)
    {
        await LoseReply(cut, api);
        state.SetIdentificationInfo(new IdentificationInfoFormModel { NationalId = "987654321", IdNationality = "Brazil" });
        await cut.Find("button:contains('Create Customer')").ClickAsync();
    }
}
