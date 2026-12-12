using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class StaffDirectoryEndpointTests
{
    private const string Endpoint = "/api/v1/staff";

    [Fact]
    public async Task A_single_admin_installation_reports_one_active_member_after_sign_in()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var ensured = await client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);
        var directory = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);

        // Assert
        ensured.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ensured.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var read = directory.ShouldNotBeNull();
        read.ActiveStaffCount.ShouldBe(1);
        read.RequiresSecondPerson.ShouldBeFalse();
        read.Members.ShouldHaveSingleItem().SubjectId.ShouldBe("test-user");
    }

    [Fact]
    public async Task An_admin_adds_and_deactivates_a_member_and_the_count_follows()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno" };

        // Act
        using var added = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var afterAdd = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);
        using var duplicate = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var location = added.Headers.Location.ShouldNotBeNull();
        using var deactivated = await client.PostAsync(new Uri(location + "/deactivate", UriKind.Relative), null, ct);
        var afterDeactivation = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);

        // Assert
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        afterAdd.ShouldNotBeNull().ActiveStaffCount.ShouldBe(2);
        afterAdd.RequiresSecondPerson.ShouldBeTrue();
        afterDeactivation.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task The_last_active_member_cannot_be_deactivated()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var ensured = await client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);
        var memberId = store.Members.ShouldHaveSingleItem().Id;

        // Act
        using var response = await client.PostAsync(new Uri($"{Endpoint}/{memberId}/deactivate", UriKind.Relative), null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        store.Members.ShouldHaveSingleItem().IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Registering_a_blank_subject_or_name_is_a_validation_problem_and_adds_no_member()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "", DisplayName = " " };

        // Act
        using var response = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe("test-user");
    }

    [Fact]
    public async Task Deactivating_an_unknown_member_is_not_found()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var ensured = await client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);

        // Act
        using var response = await client.PostAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}/deactivate", UriKind.Relative), null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        store.Members.ShouldHaveSingleItem().IsActive.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Operator", "GET", "")]
    [InlineData("Reader", "POST", "")]
    [InlineData("OperationsScheduleController", "POST", "/initial-member")]
    public async Task Only_admins_can_read_or_change_the_directory(string role, string method, string path)
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var request = AdminApiMutationRequestFactory.Create(method, Endpoint + path);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        store.Members.ShouldBeEmpty();
    }
}
