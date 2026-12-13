using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SharedKernel.BuildingBlocks;
using SharedKernel.DispositionHold.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Covers how the Admin pipeline answers a command that loses the race for a unique value.</summary>
public sealed class AdminUniqueViolationBehaviorTests
{
    private static readonly DeleteTourCommand Command = new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-1", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public static TheoryData<string, ResultError?> MappedRules => new()
    {
        { AdminUniqueRules.CallerSentId, CreationErrors.AlreadyCreated().ErrorDetails },
        { AdminUniqueRules.LostRace, ConcurrencyConflictResults.Stale().ErrorDetails },
        { DispositionHoldUniqueRules.HoldId, CreationErrors.AlreadyCreated().ErrorDetails },
        { CustomerSchema.EmailUniqueRule, CustomerErrors.EmailAlreadyExists().ErrorDetails }
    };

    [Theory]
    [MemberData(nameof(MappedRules))]
    public async Task A_lost_race_has_the_error_of_the_check_that_finds_the_same_conflict_first(string rule, ResultError? expected)
    {
        // Arrange
        var map = new UniqueRuleMap();
        AdminUniqueRules.Map(map);
        var sut = new AdminUniqueViolationBehavior<DeleteTourCommand, Result>(map);

        // Act
        var result = await sut.Handle(Command, () => throw new UniqueConstraintViolationException(rule, null), TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(expected);
    }

    [Fact]
    public void Every_record_whose_identifier_the_caller_sends_has_the_rule_on_its_key()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>().UseNpgsql("Host=localhost;Database=caller-sent-identifiers").Options;
        using var context = new AdminWriteDbContext(options);

        // Act
        var records = context.GetService<IDesignTimeModel>().Model.GetEntityTypes()
            .Where(type => Equals(type.FindPrimaryKey()?.FindAnnotation(UniqueRuleBuilderExtensions.AnnotationName)?.Value, AdminUniqueRules.CallerSentId))
            .Select(type => type.ClrType.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        records.ShouldBe(["Booking", "Customer", "DocumentHoldReleaseRequest", "StaffMember", "SubjectRequestCase", "Tour"]);
    }

    [Fact]
    public void Every_key_and_index_that_only_a_lost_race_can_violate_has_the_rule()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>().UseNpgsql("Host=localhost;Database=lost-races").Options;
        using var context = new AdminWriteDbContext(options);

        // Act
        var tables = context.GetService<IDesignTimeModel>().Model.GetEntityTypes().ToArray();
        var keys = tables
            .Where(type => Equals(type.FindPrimaryKey()?.FindAnnotation(UniqueRuleBuilderExtensions.AnnotationName)?.Value, AdminUniqueRules.LostRace))
            .Select(type => type.GetTableName());
        var indexes = tables.SelectMany(type => type.GetIndexes())
            .Where(index => Equals(index.FindAnnotation(UniqueRuleBuilderExtensions.AnnotationName)?.Value, AdminUniqueRules.LostRace))
            .Select(index => index.GetDatabaseName());

        // Assert
        keys.Order(StringComparer.Ordinal).ToArray().ShouldBe(
            ["BookingPaymentHistories", "DocumentArtifactBodies", "TourSettings", "control_audit", "directory", "inbox_messages", "messaging_control_audit",
            "recovery", "recovery_actions", "settings"]);
        indexes.Order(StringComparer.Ordinal).ToArray().ShouldBe(
            ["IX_PaymentAudits_Sequence", "IX_Tours_Identifier", "IX_members_SubjectId", "IX_messaging_control_audit_EventId_ReleasedFailureAt", "IX_release_requests_HoldId"]);
    }
}
