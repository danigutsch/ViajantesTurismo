using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Covers which name the first member is registered under and how an empty registration is refused.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class StaffDirectoryDisplayNameTests
{
    [Theory]
    [InlineData("name", "Synthetic Owner")]
    [InlineData("preferred_username", "synthetic.owner")]
    public async Task The_first_member_is_registered_under_the_name_the_identity_provider_sent(string claimType, string claimValue)
    {
        // Arrange
        await using var staff = StaffDirectoryScenario.Create(configure: services => ClaimAppender.Apply(services, claimType, claimValue));
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var ensured = await staff.Client.PostAsync(new Uri("/api/v1/staff/initial-member", UriKind.Relative), null, ct);

        // Assert
        ensured.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        staff.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe(claimValue);
    }

    [Fact]
    public async Task Registering_a_member_without_a_subject_or_name_is_a_validation_problem_and_adds_no_member()
    {
        // Arrange
        await using var staff = StaffDirectoryScenario.Create();
        var ct = TestContext.Current.CancellationToken;
        using var input = new StringContent("""{"id":"01980000-0000-7000-8000-000000000001","subjectId":null,"displayName":null,"role":"Admin","roleConfirmed":true}""", System.Text.Encoding.UTF8, "application/json");

        // Act
        using var response = await staff.Client.PostAsync(new Uri("/api/v1/staff", UriKind.Relative), input, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        staff.Store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe("test-user");
    }
}
