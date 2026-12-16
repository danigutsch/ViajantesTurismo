using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Tours;

public sealed partial class Tour
{
    /// <summary>Gets the stable identifier of the accepted retirement.</summary>
    public Guid? RetirementId
    {
        get; private set;
    }

    /// <summary>Gets the UTC instant when the tour stopped accepting active operations.</summary>
    public DateTimeOffset? RetiredAt
    {
        get; private set;
    }

    /// <summary>Gets the UTC instant when Catalog completed the visibility change.</summary>
    public DateTimeOffset? CatalogRetirementAppliedAt
    {
        get; private set;
    }

    /// <summary>Gets whether the tour has retired from active use.</summary>
    public bool IsRetired => RetirementId.HasValue;

    /// <summary>Retires the tour while preserving its booking history and relationships.</summary>
    /// <param name="retirementId">The stable identifier of the requested retirement.</param>
    /// <param name="actorId">The authenticated opaque actor identifier.</param>
    /// <param name="retiredAt">The server-captured retirement instant.</param>
    /// <returns>Success, a validation failure, or a conflict when the tour is retired or has active bookings.</returns>
    public Result Retire(Guid retirementId, string actorId, DateTimeOffset retiredAt)
    {
        if (retirementId == Guid.Empty)
        {
            return TourErrors.InvalidRetirementId();
        }

        if (string.IsNullOrWhiteSpace(actorId) || actorId.Length > TourRetirementAuditRecord.MaxActorIdLength)
        {
            return TourErrors.InvalidRetirementActor();
        }

        if (IsRetired)
        {
            return RetirementId == retirementId ? CreationResults.AlreadyCreated() : TourErrors.TourIsRetired();
        }

        if (_bookings.Any(booking => booking.IsPending || booking.IsConfirmed))
        {
            return TourErrors.CannotRetireWithActiveBookings();
        }

        var retiredAtUtc = retiredAt.ToUniversalTime();
        RetirementId = retirementId;
        RetiredAt = retiredAtUtc;
        _domainEvents.Add(new TourRetiredDomainEvent(Id, retirementId, actorId, retiredAtUtc));
        return Result.Ok();
    }

    /// <summary>Records when Catalog applied the retirement; a repeat and the answer to another retirement change nothing.</summary>
    /// <param name="retirementId">The retirement that Catalog applied.</param>
    /// <param name="appliedAt">The instant when Catalog withdrew the tour.</param>
    public void RecordCatalogRetirement(Guid retirementId, DateTimeOffset appliedAt)
    {
        if (RetirementId == retirementId)
        {
            CatalogRetirementAppliedAt ??= appliedAt.ToUniversalTime();
        }
    }
}
