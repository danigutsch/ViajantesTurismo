using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Customers.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Opens the edit page of a stored customer.</summary>
internal static class EditPageActions
{
    /// <summary>Stores a customer and opens the edit page.</summary>
    public static async Task<IRenderedComponent<Edit>> Open(BunitContext context, CancellationToken ct)
    {
        var customer = BuildCreateCustomerDto(firstName: "Ana");
        await context.Services.GetRequiredService<ICustomersApiClient>().CreateCustomer(customer, ct);
        return context.Render<Edit>(parameters => parameters.Add(page => page.Id, customer.Id));
    }

    /// <summary>Renders the edit page of a customer and waits until the form can be submitted.</summary>
    public static async Task<IRenderedComponent<Edit>> Show(BunitContext context, Guid customerId)
    {
        var cut = context.Render<Edit>(parameters => parameters.Add(page => page.Id, customerId));
        await cut.InvokeAsync(() => Task.CompletedTask);
        await cut.WaitForStateAsync(() => cut.Markup.Contains("Update Customer", StringComparison.Ordinal));
        return cut;
    }

    /// <summary>Returns the first name that the API stores.</summary>
    public static string StoredFirstName(LostReplyAdminApi api) =>
        api.OnlyRecord()["personalInfo"].ShouldNotBeNull()["firstName"].ShouldNotBeNull().GetValue<string>();
}
