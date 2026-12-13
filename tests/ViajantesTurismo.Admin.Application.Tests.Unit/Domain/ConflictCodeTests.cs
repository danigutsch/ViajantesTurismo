using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Covers the conflicts that a caller has to tell from any other conflict.</summary>
public sealed class ConflictCodeTests
{
    [Fact]
    public void A_repeated_create_carries_the_code_that_the_clients_read()
    {
        // Act
        var error = CreationErrors.AlreadyCreated().ErrorDetails;

        // Assert
        error.ShouldNotBeNull().Code.ShouldBe(ApiProblemCodes.AlreadyCreated);
    }

    [Fact]
    public void A_used_email_has_a_code_of_its_own()
    {
        // Act
        var error = CustomerErrors.EmailAlreadyExists().ErrorDetails;

        // Assert
        error.ShouldNotBeNull().Code.ShouldBe("customer_email_exists");
    }
}
