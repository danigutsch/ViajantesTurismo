using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class StaffDirectoryApiClientTests
{
    [Fact]
    public async Task The_directory_is_read_with_its_members_and_second_person_requirement()
    {
        // Arrange
        using var api = RecordedApi.Replying("""
                {"activeApproverCount":1,"requiresSecondPerson":false,
                 "members":[{"id":"11111111-1111-1111-1111-111111111111","subjectId":"subject-1","displayName":"Ada","role":"Admin",
                             "isActive":true,"registeredAt":"2026-12-09T09:00:00Z"}]}
                """);
        var sut = new StaffDirectoryApiClient(api.Client);

        // Act
        var outcome = await sut.Read(TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("GET /api/v1/staff");
        var directory = outcome.ShouldSucceed();
        directory.ActiveApproverCount.ShouldBe(1);
        directory.RequiresSecondPerson.ShouldBeFalse();
        var member = directory.Members.ShouldHaveSingleItem();
        member.DisplayName.ShouldBe("Ada");
        member.Role.ShouldBe(StaffRoleDto.Admin);
        member.DeactivatedAt.ShouldBeNull();
    }

    [Fact]
    public async Task A_directory_without_its_required_values_is_malformed()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse("{}"));
        var sut = new StaffDirectoryApiClient(httpClient);

        // Act
        var outcome = await sut.Read(TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task Ensuring_the_initial_member_posts_without_a_body()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new StaffDirectoryApiClient(api.Client);

        // Act
        var outcome = await sut.EnsureInitialMember(TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/staff/initial-member");
        api.Body.ShouldBeNull();
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Registering_a_member_posts_the_identifier_subject_and_display_name()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.Created);
        var sut = new StaffDirectoryApiClient(api.Client);
        var memberId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.Register(
            new CreateStaffMemberDto { Id = memberId, SubjectId = "subject-2", DisplayName = "Grace", Role = StaffRoleDto.Admin, RoleConfirmed = true },
            TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/staff");
        api.Body.ShouldBe($$"""{"id":"{{memberId}}","subjectId":"subject-2","displayName":"Grace","role":"Admin","roleConfirmed":true}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Changing_a_role_posts_the_role_and_the_provider_confirmation_to_the_member()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new StaffDirectoryApiClient(api.Client);
        var memberId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.ChangeRole(memberId, new ChangeStaffMemberRoleDto { Role = StaffRoleDto.Admin, RoleConfirmed = true }, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"POST /api/v1/staff/{memberId}/role");
        api.Body.ShouldBe("""{"role":"Admin","roleConfirmed":true}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Changing_a_role_requires_a_request()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var sut = new StaffDirectoryApiClient(httpClient);
        Func<Task> change = async () => await sut.ChangeRole(Guid.CreateVersion7(), null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await change.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }

    [Fact]
    public async Task Registering_a_member_names_the_refused_field_of_a_validation_problem()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse(
            """{"errors":{"SubjectId":["The subject is already registered."]}}""",
            HttpStatusCode.BadRequest));
        var sut = new StaffDirectoryApiClient(httpClient);

        // Act
        var outcome = await sut.Register(
            new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "subject-1", DisplayName = "Ada", Role = StaffRoleDto.Admin },
            TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBeValidationProblem("SubjectId", "The subject is already registered.");
    }

    [Fact]
    public async Task Registering_a_member_requires_a_request()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Created));
        var sut = new StaffDirectoryApiClient(httpClient);
        Func<Task> register = async () => await sut.Register(null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await register.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    public async Task Deactivating_a_member_posts_to_the_route_of_the_member_and_maps_the_outcome(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        var memberId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(status);
        var sut = new StaffDirectoryApiClient(api.Client);

        // Act
        var outcome = await sut.Deactivate(
            memberId, new DeactivateStaffMemberDto { Reason = StaffDeactivationReasonDto.LeftTheCompany }, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"POST /api/v1/staff/{memberId}/deactivate");
        api.Body.ShouldBe("""{"reason":"LeftTheCompany"}""");
        outcome.ShouldBeRefused(expected, status);
    }

    [Fact]
    public async Task Deactivating_a_member_requires_a_request()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var sut = new StaffDirectoryApiClient(httpClient);
        Func<Task> deactivate = async () => await sut.Deactivate(Guid.CreateVersion7(), null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await deactivate.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }
}
