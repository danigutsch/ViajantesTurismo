using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Customers.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Opens the edit page of a stored customer over an API with entity tags.</summary>
internal static class EditPageActions
{
    /// <summary>Stores a customer and opens the edit page.</summary>
    public static async Task<IRenderedComponent<Edit>> Open(BunitContext context, CancellationToken ct)
    {
        context.Services.AddSingleton<ICountryService>(new FakeCountryService());
        var customer = BuildCreateCustomerDto(firstName: "Ana");
        await context.Services.GetRequiredService<ICustomersApiClient>().CreateCustomer(customer, ct);
        return context.Render<Edit>(parameters => parameters.Add(page => page.Id, customer.Id));
    }

    /// <summary>Returns the first name that the API stores.</summary>
    public static string StoredFirstName(LostReplyAdminApi api) =>
        api.OnlyRecord()["personalInfo"].ShouldNotBeNull()["firstName"].ShouldNotBeNull().GetValue<string>();
}
