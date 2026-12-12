using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Opens the edit page of a stored tour over an API with entity tags.</summary>
internal static class EditPageActions
{
    /// <summary>Stores a tour and opens its edit page.</summary>
    public static async Task<IRenderedComponent<Edit>> Open(BunitContext context, CancellationToken ct)
    {
        var tour = BuildCreateTourDto(name: "Cuba Adventure");
        await context.Services.GetRequiredService<IToursApiClient>().CreateTour(tour, ct);
        return context.Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));
    }

    /// <summary>Types a name and submits the form.</summary>
    public static async Task SaveName(IRenderedComponent<Edit> cut, string name)
    {
        await cut.Find("#name").ChangeAsync(name);
        await cut.Find("form").SubmitAsync();
    }

    /// <summary>Returns the name that the API stores.</summary>
    public static string StoredName(LostReplyAdminApi api) => api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>();
}
