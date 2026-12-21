using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class ActiveApproverEndpointTests
{
    private const string CallerSubject = "test-user";
    private const string OtherSubject = "staff-0002";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task An_admin_may_decide_while_the_directory_is_empty_so_the_first_admin_can_register()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();

        // Act
        var status = await StaffDirectoryProbe.ReadStatus(store);

        // Assert
        status.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_admin_the_directory_lists_as_active_may_decide()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        store.Add(StaffMember.RegisterInitial(CallerSubject, "Caller", Now).Value);

        // Act
        var status = await StaffDirectoryProbe.ReadStatus(store);

        // Assert
        status.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_provider_admin_the_directory_does_not_list_cannot_decide()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        store.Add(StaffMember.RegisterInitial(OtherSubject, "Other", Now).Value);

        // Act
        var status = await StaffDirectoryProbe.ReadStatus(store);

        // Assert
        status.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_deactivated_admin_cannot_decide_even_while_the_provider_still_grants_the_role()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        var other = StaffMember.RegisterInitial(OtherSubject, "Other", Now).Value;
        var caller = StaffMember.Register(Guid.CreateVersion7(), CallerSubject, "Caller", StaffRole.Admin, OtherSubject, Now, ActiveStaff.Of([OtherSubject])).Value;
        caller.Deactivate(StaffDeactivationReason.Other, OtherSubject, Now, ActiveStaff.Of([OtherSubject, CallerSubject])).IsSuccess.ShouldBeTrue();
        store.Add(other);
        store.Add(caller);

        // Act
        var status = await StaffDirectoryProbe.ReadStatus(store);

        // Assert
        status.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_operator_listed_in_the_directory_still_cannot_decide()
    {
        // Arrange
        var store = new InMemoryStaffDirectoryStore();
        var other = StaffMember.RegisterInitial(OtherSubject, "Other", Now).Value;
        store.Add(other);
        store.Add(StaffMember.Register(Guid.CreateVersion7(), CallerSubject, "Caller", StaffRole.Operator, OtherSubject, Now, ActiveStaff.Of([OtherSubject])).Value);

        // Act
        var status = await StaffDirectoryProbe.ReadStatus(store, "Operator");

        // Assert
        status.ShouldBe(HttpStatusCode.Forbidden);
    }
}
