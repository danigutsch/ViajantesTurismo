using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tours.DeleteTour;

/// <summary>Requests retirement of the active Tour resource.</summary>
/// <param name="TourId">The tour identifier.</param>
/// <param name="RetirementId">The retirement identifier chosen by the caller.</param>
/// <param name="ActorId">The authenticated opaque actor identifier.</param>
/// <param name="RequestedAt">The server-captured UTC request instant.</param>
public sealed record DeleteTourCommand(Guid TourId, Guid RetirementId, string ActorId, DateTimeOffset RequestedAt) : ICommand<Result>;
