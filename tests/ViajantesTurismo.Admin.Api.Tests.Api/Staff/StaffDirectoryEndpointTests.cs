using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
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
        read.ActiveApproverCount.ShouldBe(1);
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
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno", Role = StaffRoleDto.Admin, RoleConfirmed = true };

        // Act
        using var added = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var afterAdd = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);
        using var duplicate = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var location = added.Headers.Location.ShouldNotBeNull();
        using var deactivated = await client.PostAsJsonAsync(new Uri(location + "/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.LeftTheCompany }, ct);
        var afterDeactivation = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);

        // Assert
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        afterAdd.ShouldNotBeNull().ActiveApproverCount.ShouldBe(2);
        afterAdd.RequiresSecondPerson.ShouldBeTrue();
        afterDeactivation.ShouldNotBeNull().ActiveApproverCount.ShouldBe(1);
    }

    [Fact]
    public async Task The_last_active_admin_cannot_be_deactivated()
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
        using var response = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{memberId}/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.Other }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        store.Members.ShouldHaveSingleItem().IsActive.ShouldBeTrue();
    }

    [Theory]
    [InlineData(StaffDeactivationReasonDto.None)]
    [InlineData((StaffDeactivationReasonDto)99)]
    public async Task Deactivating_without_a_named_reason_is_a_validation_problem_and_keeps_the_member_active(StaffDeactivationReasonDto reason)
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno", Role = StaffRoleDto.Operator };
        using var added = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var location = added.Headers.Location.ShouldNotBeNull();

        // Act
        using var response = await client.PostAsJsonAsync(new Uri(location + "/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = reason }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Members.Where(member => member.SubjectId == "staff-0002").ShouldHaveSingleItem().IsActive.ShouldBeTrue();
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
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "", DisplayName = " ", Role = StaffRoleDto.Admin, RoleConfirmed = true };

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
        using var response = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.Other }, ct);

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

    [Fact]
    public async Task An_operator_and_a_reader_are_listed_with_their_role_but_never_count_toward_the_two_person_control()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var operatorInput = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "operator-0001", DisplayName = "Olga", Role = StaffRoleDto.Operator };
        var readerInput = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "reader-0001", DisplayName = "Rui", Role = StaffRoleDto.Reader };

        // Act
        using var addedOperator = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), operatorInput, ct);
        using var addedReader = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), readerInput, ct);
        var directory = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);
        using var deactivated = await client.PostAsJsonAsync(new Uri(addedOperator.Headers.Location + "/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.Other }, ct);

        // Assert
        addedOperator.StatusCode.ShouldBe(HttpStatusCode.Created);
        addedReader.StatusCode.ShouldBe(HttpStatusCode.Created);
        var read = directory.ShouldNotBeNull();
        read.ActiveApproverCount.ShouldBe(1);
        read.RequiresSecondPerson.ShouldBeFalse();
        read.Members.Select(member => member.Role).ShouldBe([StaffRoleDto.Admin, StaffRoleDto.Operator, StaffRoleDto.Reader]);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task The_last_admin_cannot_be_deactivated_while_an_operator_is_active()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var ensured = await client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);
        var adminId = store.Members.ShouldHaveSingleItem().Id;
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "operator-0001", DisplayName = "Olga", Role = StaffRoleDto.Operator };
        using var added = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);

        // Act
        using var response = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{adminId}/deactivate", UriKind.Relative), new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.Other }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        store.Members.Count(member => member.IsActive).ShouldBe(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public async Task Registering_a_member_with_no_or_an_unknown_role_is_a_validation_problem(int role)
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var content = new StringContent(
            $$"""{"id":"{{Guid.CreateVersion7()}}","subjectId":"staff-0002","displayName":"Bruno","role":{{role}}}""",
            System.Text.Encoding.UTF8,
            "application/json");

        // Act
        using var response = await client.PostAsync(new Uri(Endpoint, UriKind.Relative), content, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe("test-user");
    }

    [Fact]
    public async Task An_admin_promotes_an_operator_with_the_provider_confirmation_and_the_count_follows()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "operator-0001", DisplayName = "Olga", Role = StaffRoleDto.Operator };
        using var added = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        var route = new Uri($"{Endpoint}/{input.Id}/role", UriKind.Relative);

        // Act
        using var unconfirmed = await client.PostAsJsonAsync(route, new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Admin }, ct);
        using var promoted = await client.PostAsJsonAsync(route, new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Admin, RoleConfirmed = true }, ct);
        var directory = await client.GetFromJsonAsync<GetStaffDirectoryDto>(new Uri(Endpoint, UriKind.Relative), ct);
        using var again = await client.PostAsJsonAsync(route, new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Admin, RoleConfirmed = true }, ct);

        // Assert
        unconfirmed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        promoted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        directory.ShouldNotBeNull().ActiveApproverCount.ShouldBe(2);
    }

    [Fact]
    public async Task The_last_admin_cannot_be_demoted_and_an_unknown_member_or_role_is_refused()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var ensured = await client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);
        var adminId = store.Members.ShouldHaveSingleItem().Id;

        // Act
        using var demoted = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{adminId}/role", UriKind.Relative), new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Reader }, ct);
        using var unknown = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}/role", UriKind.Relative), new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Reader }, ct);
        using var undefined = await client.PostAsJsonAsync(new Uri($"{Endpoint}/{adminId}/role", UriKind.Relative), new
        {
            role = 99
        }, ct);

        // Assert
        demoted.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        undefined.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Members.ShouldHaveSingleItem().Role.ShouldBe(StaffRole.Admin);
    }

    [Fact]
    public async Task Registering_an_admin_without_the_provider_confirmation_is_a_validation_problem()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var input = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno", Role = StaffRoleDto.Admin };

        // Act
        using var response = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Members.ShouldBeEmpty();
    }
}
