using Microsoft.Extensions.DependencyInjection;
using ViajantesTurismo.Admin.Application.Customers.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportRegistrationTests
{
    [Fact]
    public void Customer_import_registers_its_workflow_and_conflict_detector_once_per_scope()
    {
        // Act
        var services = CustomerImportRegistrationTestServices.RegisterTwice();

        // Assert
        services.Select(service => (service.ServiceType, service.Lifetime)).ShouldBe(
        [
            (typeof(CustomerImportConflictDetector), ServiceLifetime.Scoped),
            (typeof(CustomerImportWorkflowService), ServiceLifetime.Scoped),
        ]);
    }

    [Fact]
    public void Customer_import_registration_rejects_a_missing_service_collection()
    {
        // Arrange
        Action register = () => CustomerImportServiceCollectionExtensions.AddCustomerImport(null!);

        // Act
        var exception = register.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("services");
    }
}
