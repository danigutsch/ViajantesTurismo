using Microsoft.Extensions.DependencyInjection;
using ViajantesTurismo.Admin.Application.Customers.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Builds service collections for customer import registration tests.</summary>
internal static class CustomerImportRegistrationTestServices
{
    /// <summary>Adds the customer import registration twice to an empty collection and returns it.</summary>
    public static IServiceCollection RegisterTwice()
    {
        var services = new ServiceCollection();
        services.AddCustomerImport();
        services.AddCustomerImport();
        return services;
    }
}
