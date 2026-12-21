using Edit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Opens and uses the edit page of a tour in the fake API.</summary>
internal static class EditTourPageSteps
{
    /// <summary>Creates a tour and opens its page with the fields filled.</summary>
    public static async Task<IRenderedComponent<Edit>> OpenEditPageOfNewTour(this BunitContext context, FakeToursApiClient tours)
    {
        var tour = await EditPageTestsHelper.CreateTestTour(tours);
        return await context.OpenEditPage(tour.Id);
    }

    /// <summary>Opens the page of a tour and waits for its fields.</summary>
    public static async Task<IRenderedComponent<Edit>> OpenEditPage(this BunitContext context, Guid tourId)
    {
        var cut = context.Render<Edit>(parameters => parameters.Add(page => page.Id, tourId));
        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);
        return cut;
    }

    /// <summary>Types a new name and submits without waiting for the save and redirect to finish.</summary>
    public static async Task Rename(this IRenderedComponent<Edit> cut, string name = "Updated Tour")
    {
        await cut.InvokeAsync(() => cut.Find("input#name").Change(name));
        await cut.InvokeAsync(() => cut.Find("form").Submit());
    }

    /// <summary>Waits for the redirect notice and cancels the redirect.</summary>
    public static async Task CancelRedirect(this IRenderedComponent<Edit> cut)
    {
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-info").Count > 0);
        var cancelButton = cut.FindAll("button").First(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal));
        await cut.InvokeAsync(() => cancelButton.Click());
    }
}
