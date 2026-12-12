using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Tours;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours;

public sealed class TourRetirementMappingTests
{
    private static readonly DateTimeOffset RetiredAt = new(2030, 1, 5, 14, 0, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Retirement_audit_names_the_actor_and_the_UTC_retirement_instant_not_the_dispatch_time()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var retirementId = Guid.CreateVersion7();
        tour.Retire(retirementId, "admin-subject", RetiredAt).IsSuccess.ShouldBeTrue();
        var retired = tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldHaveSingleItem();

        // Act
        var record = TourRetirementAuditTrailMappings.Map(retired, RetiredAt.AddHours(3));

        // Assert
        record.RetirementId.ShouldBe(retirementId);
        record.TourId.ShouldBe(tour.Id);
        record.ActorId.ShouldBe("admin-subject");
        record.OccurredAtUtc.ShouldBe(RetiredAt.UtcDateTime);
        record.OccurredAtUtc.Kind.ShouldBe(DateTimeKind.Utc);
        record.Outcome.ShouldBe(ResultStatus.Ok);
    }

    [Fact]
    public void Retirement_integration_event_is_identified_by_the_retirement_and_carries_no_actor()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var retirementId = Guid.CreateVersion7();
        tour.Retire(retirementId, "admin-subject", RetiredAt).IsSuccess.ShouldBeTrue();
        var retired = tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldHaveSingleItem();
        var occurredAt = RetiredAt.AddSeconds(2);

        // Act
        var integrationEvent = TourIntegrationEventMappings.MapTourRetired(retired, Guid.CreateVersion7(), occurredAt);

        // Assert
        integrationEvent.EventId.ShouldBe(retirementId);
        integrationEvent.OccurredAt.ShouldBe(occurredAt);
        integrationEvent.AdminTourId.ShouldBe(tour.Id);
        integrationEvent.RetirementId.ShouldBe(retirementId);
    }
}
