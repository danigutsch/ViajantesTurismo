using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class CustomerAnonymizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Anonymize_replaces_every_identifying_and_sensitive_value_and_records_when()
    {
        // Arrange
        var customer = EntityBuilders.BuildCustomer(new CustomerOptions(
            FirstName: "Ana", LastName: "Silva", Email: "ana.silva@example.test", Instagram: "@ana", Allergies: "Peanuts",
            CompanionId: Guid.CreateVersion7()));

        // Act
        var result = customer.Anonymize(Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        customer.IsAnonymized.ShouldBeTrue();
        customer.AnonymizedAt.ShouldBe(Now);
        customer.PersonalInfo.FirstName.ShouldBe(Customer.AnonymizedText);
        customer.PersonalInfo.LastName.ShouldBe(Customer.AnonymizedText);
        customer.ContactInfo.Email.Value.ShouldBe($"anonymized-{customer.Id:N}@anonymized.invalid");
        customer.ContactInfo.Instagram.ShouldBeNull();
        customer.IdentificationInfo.NationalId.ShouldBe(Customer.AnonymizedText);
        customer.MedicalInfo.Allergies.ShouldBeNull();
        customer.EmergencyContact.Name.ShouldBe(Customer.AnonymizedText);
        customer.AccommodationPreferences.CompanionId.ShouldBeNull();
        customer.Address.Street.ShouldBe(Customer.AnonymizedText);
    }

    [Fact]
    public void An_anonymized_customer_is_not_anonymized_again_and_cannot_be_revised_back_into_a_person()
    {
        // Arrange
        var customer = EntityBuilders.BuildCustomer(null);
        var definition = CustomerMapper.MapToDefinition(EntityBuilders.BuildCustomer(new CustomerOptions(FirstName: "Ana")));
        customer.Anonymize(Now).IsSuccess.ShouldBeTrue();

        // Act
        var again = customer.Anonymize(Now.AddMinutes(1));
        var revised = customer.Revise(definition, DateOnly.FromDateTime(Now.UtcDateTime));

        // Assert
        again.Status.ShouldBe(ResultStatus.Conflict);
        revised.Status.ShouldBe(ResultStatus.Conflict);
        customer.PersonalInfo.FirstName.ShouldBe(Customer.AnonymizedText);
        customer.AnonymizedAt.ShouldBe(Now);
    }
}
