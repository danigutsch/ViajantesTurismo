using System.Text.Json;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

public sealed class AdminReadContractJsonTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Customer_summary_round_trips_and_omits_absent_links()
    {
        // Arrange
        var customer = DtoBuilders.BuildCustomerDto(firstName: "Ana", lastName: "Souza", bikeType: BikeTypeDto.EBike);

        // Act
        var json = JsonSerializer.SerializeToElement(customer, Web);
        var restored = json.Deserialize<GetCustomerDto>(Web);

        // Assert
        ContractWireShape.Names(json).ShouldBe("id,firstName,lastName,email,mobile,nationality,bikeType");
        restored.ShouldBe(customer);
    }

    [Fact]
    public void Customer_details_put_every_profile_section_on_the_wire()
    {
        // Arrange
        var customer = DtoBuilders.BuildCustomerDetailsDto();

        // Act
        var json = JsonSerializer.SerializeToElement(customer, Web);
        var restored = json.Deserialize<CustomerDetailsDto>(Web).ShouldNotBeNull();

        // Assert
        ContractWireShape.Names(json).ShouldBe(
            "id,personalInfo,identificationInfo,contactInfo,address,physicalInfo,accommodationPreferences,emergencyContact,medicalInfo");
        restored.Id.ShouldBe(customer.Id);
        restored.PersonalInfo.FirstName.ShouldBe(customer.PersonalInfo.FirstName);
        restored.ContactInfo.Email.ShouldBe(customer.ContactInfo.Email);
        restored.Links.ShouldBeNull();
    }

    [Fact]
    public void Customer_list_item_round_trips_its_identifying_fields()
    {
        // Arrange
        var item = new GetCustomerListItemDto(
            new Guid("0198f2a0-0000-7000-8000-000000000201"), "Ana", "Souza", "ana.souza@example.com", "+5511999999999", "Brazilian");

        // Act
        var json = JsonSerializer.SerializeToElement(item, Web);
        var restored = json.Deserialize<GetCustomerListItemDto>(Web);

        // Assert
        json.GetProperty("email").GetString().ShouldBe("ana.souza@example.com");
        json.GetProperty("lastName").GetString().ShouldBe("Souza");
        restored.ShouldBe(item);
    }

    [Fact]
    public void Tour_list_item_round_trips_pricing_and_capacity_facts()
    {
        // Arrange
        var item = DtoBuilders.ToTourListItem(DtoBuilders.WithCapacityFacts(DtoBuilders.BuildTourDto()));

        // Act
        var json = JsonSerializer.SerializeToElement(item, Web);
        var restored = json.Deserialize<GetTourListItemDto>(Web);

        // Assert
        json.GetProperty("identifier").GetString().ShouldBe(item.Identifier);
        json.GetProperty("singleRoomSupplementPrice").GetDecimal().ShouldBe(item.SingleRoomSupplementPrice);
        json.GetProperty("availableSpots").GetInt32().ShouldBe(item.AvailableSpots);
        restored.ShouldBe(item);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tour_retirement_reports_completion_only_once_it_finished(bool completed)
    {
        // Arrange
        var retiredAt = new DateTimeOffset(2030, 5, 6, 7, 8, 9, TimeSpan.Zero);
        var retirement = new GetTourRetirementDto
        {
            TourId = new Guid("0198f2a0-0000-7000-8000-000000000202"),
            RetiredAt = retiredAt,
            CompletedAt = completed ? retiredAt.AddMinutes(5) : null,
        };

        // Act
        var json = JsonSerializer.SerializeToElement(retirement, Web);
        var restored = json.Deserialize<GetTourRetirementDto>(Web);

        // Assert
        ContractWireShape.Names(json).ShouldBe("tourId,retiredAt,completedAt");
        json.GetProperty("completedAt").ValueKind.ShouldBe(completed ? JsonValueKind.String : JsonValueKind.Null);
        restored.ShouldBe(retirement);
    }

    [Fact]
    public void Subject_request_round_trips_its_whole_lifecycle()
    {
        // Arrange
        var openedAt = new DateTimeOffset(2030, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var request = new GetSubjectRequestDto
        {
            Id = new Guid("0198f2a0-0000-7000-8000-000000000203"),
            Kind = "Erasure",
            SubjectCustomerId = new Guid("0198f2a0-0000-7000-8000-000000000204"),
            CaseReference = "CASE-2030-001",
            Status = "Closed",
            ReceivedAt = openedAt.AddDays(-1),
            OpenedBy = "staff-opener",
            OpenedAt = openedAt,
            VerificationMethod = "IdentityDocumentSighted",
            VerificationReference = "EVIDENCE-12",
            VerifiedBy = "staff-verifier",
            VerifiedAt = openedAt.AddHours(1),
            ExportDeliveryCount = 2,
            LastExportedAt = openedAt.AddHours(2),
            ErasureRequestedBy = "staff-requester",
            ErasureRequestedAt = openedAt.AddHours(3),
            ErasureRequestActiveStaffCount = 2,
            ErasureApprovedBy = "staff-approver",
            ErasureApprovedAt = openedAt.AddHours(4),
            ErasureApprovalActiveStaffCount = 2,
            RefusalReason = "Tax records must be kept",
            ErasedDraftRevisionCount = 3,
            RetainedFinalizedRevisionCount = 1,
            CustomerAnonymized = true,
            ErasedBookingNoteCount = 4,
            RestrictedFinancialRecordCount = 5,
            RejectionReasonCode = "identity-not-verified",
            ClosedAt = openedAt.AddHours(5),
        };

        // Act
        var json = JsonSerializer.SerializeToElement(request, Web);
        var restored = json.Deserialize<GetSubjectRequestDto>(Web);
        var text = request.ToString();

        // Assert
        ContractWireShape.Names(json).ShouldBe(
            "id,kind,subjectCustomerId,caseReference,status,receivedAt,openedBy,openedAt,verificationMethod,verificationReference,"
            + "verifiedBy,verifiedAt,exportDeliveryCount,lastExportedAt,erasureRequestedBy,erasureRequestedAt,"
            + "erasureRequestActiveStaffCount,erasureApprovedBy,erasureApprovedAt,erasureApprovalActiveStaffCount,refusalReason,"
            + "erasedDraftRevisionCount,retainedFinalizedRevisionCount,customerAnonymized,erasedBookingNoteCount,"
            + "restrictedFinancialRecordCount,rejectionReasonCode,closedAt");
        restored.ShouldBe(request);
        text.ShouldBe("GetSubjectRequestDto [redacted]");
    }

    [Fact]
    public void Maintenance_timeline_names_jobs_and_execution_states_by_text()
    {
        // Arrange
        var startedAt = new DateTimeOffset(2030, 7, 1, 2, 0, 0, TimeSpan.Zero);
        var failed = new DocumentMaintenanceExecutionDto(
            new Guid("0198f2a0-0000-7000-8000-000000000205"), startedAt, startedAt, startedAt.AddMinutes(1), startedAt.AddHours(1),
            DocumentMaintenanceExecutionStatus.RetryScheduled);
        var schedule = new DocumentMaintenanceScheduleDto(
            DocumentMaintenanceJob.Idempotency, false, startedAt.AddDays(1), TimeSpan.FromHours(24), null, failed)
        {
            IsDue = true,
        };
        var timeline = new GetDocumentMaintenanceTimelineDto
        {
            Runs = [new DocumentMaintenanceRunDto(startedAt.UtcDateTime, 12, 3, "Completed")],
            Next = new DocumentMaintenanceRunCursorDto(startedAt, failed.RunId),
            Schedule = schedule,
        };

        // Act
        var json = JsonSerializer.SerializeToElement(timeline, Web);
        var restored = json.Deserialize<GetDocumentMaintenanceTimelineDto>(Web).ShouldNotBeNull();

        // Assert
        ContractWireShape.At(json, "schedule/job").GetString().ShouldBe("Idempotency");
        ContractWireShape.At(json, "schedule/latestRun/status").GetString().ShouldBe("RetryScheduled");
        ContractWireShape.Names(ContractWireShape.At(json, "schedule/latestRun"))
            .ShouldBe("runId,startedAtUtc,scheduledForUtc,finishedAtUtc,retryAtUtc,status");
        ContractWireShape.Names(ContractWireShape.At(json, "runs/0")).ShouldBe("occurredAtUtc,purgedCount,heldCount,outcome");
        restored.Schedule.ShouldBe(schedule);
        restored.Next.ShouldBe(timeline.Next);
        restored.Runs.ShouldHaveSingleItem().ShouldBe(timeline.Runs[0]);
    }

    [Fact]
    public void Messaging_health_round_trips_the_optional_admin_outbox_figures()
    {
        // Arrange
        var observedAt = new DateTimeOffset(2030, 8, 1, 12, 0, 0, TimeSpan.Zero);
        var health = new GetMessagingHealthDto
        {
            ObservedAtUtc = observedAt,
            AdminPendingOutboxCount = 4,
            AdminOldestPendingOutboxEnqueuedAt = observedAt.AddMinutes(-9),
            CatalogTerminalDeliveryFailureCount = 1,
            CatalogOldestTerminalFailureAt = observedAt.AddHours(-2),
            CatalogRetryCount = 2,
            CatalogOldestRetryReceivedAt = observedAt.AddHours(-1),
            CatalogDueRetryCount = 1,
        };

        // Act
        var json = JsonSerializer.SerializeToElement(health, Web);
        var restored = json.Deserialize<GetMessagingHealthDto>(Web);

        // Assert
        json.GetProperty("adminPendingOutboxCount").GetInt64().ShouldBe(4);
        json.GetProperty("adminOldestPendingOutboxEnqueuedAt").GetDateTimeOffset().ShouldBe(observedAt.AddMinutes(-9));
        restored.ShouldBe(health);
    }
}
