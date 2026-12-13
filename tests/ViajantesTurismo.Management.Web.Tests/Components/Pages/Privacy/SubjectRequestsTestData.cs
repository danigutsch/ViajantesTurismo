namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Synthetic subject data for the subject request page.</summary>
internal static class SubjectRequestsTestData
{
    /// <summary>An export whose profile has a value in every field.</summary>
    public const string CompleteExport = """
        {"caseId":"0199f0aa-0000-7000-8000-0000000000c1","subjectCustomerId":"0199f0aa-0000-7000-8000-0000000000a1",
         "generatedAt":"2026-11-28T10:00:00Z","documents":[],"bookings":[],
         "customer":{"firstName":"Ana","lastName":"Silva","gender":"Female","birthDate":"1990-01-02","nationality":"Brazilian",
          "occupation":"Engineer","nationalId":"A123","idNationality":"BRA","email":"ana@example.test","mobile":"+5511999999999",
          "instagram":"ana.insta","facebook":"ana.face","street":"Rua 1","complement":"Apto 7","neighborhood":"Centro",
          "postalCode":"01000-000","city":"Sao Paulo","state":"SP-state","country":"BR","weightKg":60.5,"heightCentimeters":165,
          "bikeType":"EBike","roomType":"DoubleOccupancy","bedType":"SingleBed","allergies":"Peanuts","additionalMedicalInfo":"Asthma",
          "emergencyContactWithheld":true,"companionWithheld":true,"isAnonymized":false}}
        """;

    /// <summary>Builds the customer lookup with the subject of the case, Ana Silva.</summary>
    /// <returns>The fake client.</returns>
    public static FakeCustomersApiClient Customers()
    {
        var customer = BuildCustomerDetailsDto(id: Guid.Parse(SubjectRequestsScenario.CustomerId));
        var customers = new FakeCustomersApiClient();
        customers.AddCustomerDetails(customer with
        {
            PersonalInfo = customer.PersonalInfo with
            {
                FirstName = "Ana",
                LastName = "Silva"
            }
        });
        return customers;
    }
}
