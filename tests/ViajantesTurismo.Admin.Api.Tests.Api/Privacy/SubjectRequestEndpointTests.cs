using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Privacy;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class SubjectRequestEndpointTests
{
    private const string Endpoint = "/api/v1/privacy/subject-requests";

    [Fact]
    public async Task A_sole_admin_opens_verifies_and_erases_a_subjects_drafts_alone()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        var draft = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null);
        services.Records.Link(customer.Id, draft);
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();

        // Act
        using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customer.Id, "Erasure"), ct);
        using var verified = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);
        using var erased = await client.PostAsync(new Uri($"{Endpoint}/{caseId}/erasure", UriKind.Relative), null, ct);
        var read = await client.GetFromJsonAsync<GetSubjectRequestDto>(new Uri($"{Endpoint}/{caseId}", UriKind.Relative), ct);

        // Assert
        opened.StatusCode.ShouldBe(HttpStatusCode.Created);
        opened.Headers.Location.ShouldNotBeNull().ToString().ShouldBe($"{Endpoint}/{caseId:D}");
        opened.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        verified.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        erased.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var subjectCase = read.ShouldNotBeNull();
        subjectCase.Status.ShouldBe("Completed");
        subjectCase.ErasureApprovedBy.ShouldBe("test-user");
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
        subjectCase.ErasedDraftRevisionCount.ShouldBe(1);
        services.Records.ErasedDocumentIds.ShouldBe([draft.DocumentId]);
    }

    [Fact]
    public async Task With_two_active_members_the_requester_cannot_approve_their_own_erasure()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        services.Records.Link(customer.Id, SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null));
        var now = SubjectRequestTestData.Now;
        services.Staff.Add(StaffMember.RegisterInitial("test-user", "Ana", now).Value);
        services.Staff.Add(StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "test-user", now, ActiveStaff.Of(["test-user"])).Value);
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();
        using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customer.Id, "Erasure"), ct);
        using var verified = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);

        // Act
        using var requested = await client.PostAsync(new Uri($"{Endpoint}/{caseId}/erasure", UriKind.Relative), null, ct);
        using var selfApproved = await client.PostAsync(new Uri($"{Endpoint}/{caseId}/erasure/approval", UriKind.Relative), null, ct);
        var list = await client.GetFromJsonAsync<GetSubjectRequestsDto>(new Uri(Endpoint, UriKind.Relative), ct);

        // Assert
        requested.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        selfApproved.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        list.ShouldNotBeNull().Items.ShouldHaveSingleItem().Status.ShouldBe("AwaitingErasureApproval");
        services.Records.ErasedDocumentIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_access_export_is_delivered_only_after_verification()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        services.Records.Link(customer.Id, SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.Finalized, SubjectRequestTestData.Now));
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();
        using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customer.Id, "Access"), ct);

        // Act
        using var early = await client.PostAsync(new Uri($"{Endpoint}/{caseId}/access-export", UriKind.Relative), null, ct);
        using var verified = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);
        using var delivered = await client.PostAsync(new Uri($"{Endpoint}/{caseId}/access-export", UriKind.Relative), null, ct);
        var export = await delivered.Content.ReadFromJsonAsync<GetSubjectAccessExportDto>(ct);

        // Assert
        early.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        delivered.StatusCode.ShouldBe(HttpStatusCode.OK);
        delivered.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        export.ShouldNotBeNull().Documents.ShouldHaveSingleItem().Status.ShouldBe("Finalized");
    }

    [Fact]
    public async Task Invalid_unknown_and_rejected_requests_return_typed_problems()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();

        // Act
        var invalid = SubjectRequestApiTestData.Open(caseId, customer.Id, "Access") with
        {
            CaseReference = "jane@example.test"
        };
        using var badReference = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), invalid, ct);
        var badReferenceBody = await badReference.Content.ReadAsStringAsync(ct);
        using var unknownSubject = await client.PostAsJsonAsync(
            new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, Guid.CreateVersion7(), "Access"), ct);
        using var unknownCase = await client.GetAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}", UriKind.Relative), ct);
        using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customer.Id, "Access"), ct);
        using var rejected = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/rejection", UriKind.Relative), new RejectSubjectRequestDto { ReasonCode = "identity-not-confirmed" }, ct);
        using var verifyAfter = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);
        using var approveUnknown = await client.PostAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}/erasure/approval", UriKind.Relative), null, ct);

        // Assert
        badReference.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        badReferenceBody.ShouldNotContain("jane@example.test", StringComparison.Ordinal);
        unknownSubject.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknownCase.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        opened.StatusCode.ShouldBe(HttpStatusCode.Created);
        rejected.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        verifyAfter.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        approveUnknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Operator")]
    [InlineData("Reader")]
    [InlineData("OperationsScheduleController")]
    public async Task Other_roles_cannot_read_or_change_subject_requests(string role)
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var list = await client.GetAsync(new Uri(Endpoint, UriKind.Relative), ct);
        using var open = await client.PostAsJsonAsync(
            new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(Guid.CreateVersion7(), Guid.CreateVersion7(), "Access"), ct);
        using var erase = await client.PostAsync(new Uri($"{Endpoint}/{Guid.CreateVersion7()}/erasure", UriKind.Relative), null, ct);

        // Assert
        list.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        open.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        erase.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        services.Cases.Cases.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_anonymous_caller_is_unauthorized()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();

        // Act
        using var list = await client.GetAsync(new Uri(Endpoint, UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        list.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_sole_admin_erasure_anonymizes_the_customer_and_an_active_booking_refuses_another()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var erased = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "erased@example.test"));
        var travelling = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "travelling@example.test"));
        services.Customers.Seed(erased);
        services.Customers.Seed(travelling);
        services.Records.Link(travelling.Id, SubjectRequestTestData.Booking(BookingStatus.Confirmed));
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var erasedCase = Guid.CreateVersion7();
        var travellingCase = Guid.CreateVersion7();
        foreach (var (caseId, customerId) in new[] { (erasedCase, erased.Id), (travellingCase, travelling.Id) })
        {
            using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customerId, "Erasure"), ct);
            using var verified = await client.PostAsJsonAsync(
                new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);
        }

        // Act
        using var first = await client.PostAsync(new Uri($"{Endpoint}/{erasedCase}/erasure", UriKind.Relative), null, ct);
        using var second = await client.PostAsync(new Uri($"{Endpoint}/{travellingCase}/erasure", UriKind.Relative), null, ct);
        var completed = await client.GetFromJsonAsync<GetSubjectRequestDto>(new Uri($"{Endpoint}/{erasedCase}", UriKind.Relative), ct);
        var refused = await client.GetFromJsonAsync<GetSubjectRequestDto>(new Uri($"{Endpoint}/{travellingCase}", UriKind.Relative), ct);

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        second.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        erased.IsAnonymized.ShouldBeTrue();
        travelling.IsAnonymized.ShouldBeFalse();
        completed.ShouldNotBeNull().CustomerAnonymized.ShouldBe(true);
        refused.ShouldNotBeNull().RefusalReason.ShouldBe("ActiveBooking");
    }

    [Fact]
    public async Task A_future_receipt_a_reused_case_identifier_and_unknown_cases_return_typed_problems()
    {
        // Arrange
        var services = new SubjectRequestTestServices();
        var customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        await using var factory = services.CreateHost();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();
        var future = SubjectRequestApiTestData.Open(Guid.CreateVersion7(), customer.Id, "Access") with
        {
            ReceivedAt = TimeProvider.System.GetUtcNow().AddDays(2)
        };
        var reused = SubjectRequestApiTestData.Open(caseId, customer.Id, "Erasure");
        var unknown = Guid.CreateVersion7();

        // Act
        using var futureReceipt = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), future, ct);
        using var opened = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customer.Id, "Access"), ct);
        using var conflict = await client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), reused, ct);
        using var exportUnknown = await client.PostAsync(new Uri($"{Endpoint}/{unknown}/access-export", UriKind.Relative), null, ct);
        using var verifyUnknown = await client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{unknown}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);

        // Assert
        futureReceipt.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        opened.StatusCode.ShouldBe(HttpStatusCode.Created);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        exportUnknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        verifyUnknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        services.Cases.Cases.ShouldHaveSingleItem().Id.ShouldBe(caseId);
    }
}
