using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Opens a subject request whose reply is lost.</summary>
internal static class SubjectRequestRepeatedCreateActions
{
    /// <summary>Types a request for the customer and sends it once; the API saves it and the reply is lost.</summary>
    public static async Task LoseReply(IRenderedComponent<SubjectRequests> cut, LostReplyAdminApi api, string customerId)
    {
        await cut.WaitForElement("#subject-request-customer").InputAsync(new ChangeEventArgs { Value = customerId });
        await cut.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "case-1" });
        api.LosesNextReply = true;
        await cut.Find("button:contains('Open request')").ClickAsync();
    }
}
