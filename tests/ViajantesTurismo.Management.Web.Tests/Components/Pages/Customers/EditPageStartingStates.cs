namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Named starting states of the customer edit page.</summary>
internal static class EditPageStartingStates
{
    /// <summary>Stores a customer with complete details in <paramref name="customers" /> and returns them.</summary>
    public static CustomerDetailsDto StoreCustomer(this FakeCustomersApiClient customers)
    {
        var customer = BuildCustomerDetailsDto();
        customers.AddCustomerDetails(customer);
        return customer;
    }
}
