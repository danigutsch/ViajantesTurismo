using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>Shared render and form-fill steps for the document hold page tests.</summary>
internal static class HoldPageActions
{
    /// <summary>Renders the details page for a document and waits for the heading.</summary>
    public static IRenderedComponent<Details> Render(BunitContext context, Guid documentId)
    {
        var cut = context.Render<Details>(parameters => parameters.Add(page => page.Id, documentId));
        cut.WaitForAssertion(() => cut.Find("h1"));
        return cut;
    }

    /// <summary>Fills the place-hold form with valid synthetic codes and a future review date.</summary>
    public static async Task FillPlaceForm(IRenderedComponent<Details> cut)
    {
        await cut.Find("#hold-basis").ChangeAsync(new ChangeEventArgs { Value = "LegalClaim" });
        await cut.Find("#hold-purpose").ChangeAsync(new ChangeEventArgs { Value = "PURPOSE-9" });
        await cut.Find("#hold-authority").ChangeAsync(new ChangeEventArgs { Value = "AUTH-9" });
        await cut.Find("#hold-review").ChangeAsync(new ChangeEventArgs { Value = "2030-01-02" });
    }

    /// <summary>Fills the place-hold form and confirms the placement.</summary>
    public static async Task PlaceHold(IRenderedComponent<Details> cut)
    {
        await FillPlaceForm(cut);
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();
        await cut.Find("button:contains('Confirm placement')").ClickAsync();
    }

    /// <summary>Confirms the filled form. The API stores the hold, its reply is lost, and it answers every repeat with the existing hold.</summary>
    public static async Task LosePlacementReply(IRenderedComponent<Details> cut, FakeDocumentsApiClient documents, Guid documentId)
    {
        documents.PlaceHoldFailure = HttpOutcomeKind.TransportFailure;
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();
        await cut.Find("button:contains('Confirm placement')").ClickAsync();
        var sent = documents.PlacedHolds[^1].Dto;
        var stored = DocumentHoldTestData.Create(sent.Basis, sent.PurposeCode, sent.AuthorityReference, reviewDueAt: sent.ReviewDueAt) with
        {
            Id = sent.Id
        };
        documents.Holds.Add(stored);
        documents.PlaceHoldHandler = _ => Task.FromResult(new HttpOutcome<GetDocumentHoldDto>
        {
            Kind = HttpOutcomeKind.Conflict,
            StatusCode = HttpStatusCode.Conflict,
            Location = new Uri($"/api/v1/documents/{documentId}/holds/{stored.Id}", UriKind.Relative),
            Value = stored
        });
    }

    /// <summary>Clicks the release button of the hold to open the release dialog.</summary>
    public static async Task OpenRelease(IRenderedComponent<Details> cut, Guid holdId)
    {
        await cut.Find($"button[aria-label='Release hold {holdId}']").ClickAsync();
    }

    /// <summary>Types a reason code into the open release dialog.</summary>
    public static async Task EnterReleaseReason(IRenderedComponent<Details> cut, string reasonCode)
    {
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = reasonCode });
    }

    /// <summary>Submits the release dialog form.</summary>
    public static async Task SubmitRelease(IRenderedComponent<Details> cut)
    {
        await cut.Find("[role='dialog'] form").SubmitAsync();
    }

    /// <summary>Submits the place-hold form, which asks for confirmation.</summary>
    public static async Task SubmitPlaceForm(IRenderedComponent<Details> cut)
    {
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();
    }

    /// <summary>Requests the release of a hold through the release dialog with a valid synthetic reason code.</summary>
    public static async Task RequestRelease(IRenderedComponent<Details> cut, Guid holdId)
    {
        await cut.Find($"button[aria-label='Release hold {holdId}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });
        await cut.Find("[role='dialog'] form").SubmitAsync();
    }
}
