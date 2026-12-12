using ViajantesTurismo.Admin.Application.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Records the Catalog completions the worker asked Admin to apply.</summary>
internal sealed class RecordingTourRetirementCompletion : ITourRetirementCompletion
{
    /// <summary>Gets the completions recorded so far, in order.</summary>
    public List<(Guid TourId, Guid RetirementId, DateTimeOffset AppliedAt)> Applied { get; } = [];

    /// <inheritdoc />
    public Task RecordApplied(Guid tourId, Guid retirementId, DateTimeOffset appliedAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Applied.Add((tourId, retirementId, appliedAt));
        return Task.CompletedTask;
    }
}
