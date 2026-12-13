using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Answers a document command as the pipeline does when it loses a race with another request.</summary>
internal static class DocumentLostRaces
{
    /// <summary>Returns the stale-version conflict of the command, or throws the exception of the named family.</summary>
    public static object Answer(object command, string lostRace) => lostRace switch
    {
        ResultErrorCodes.ConcurrencyConflict when command is IRequest<Result<Guid>> => ConcurrencyConflictResults.Stale<Guid>(),
        ResultErrorCodes.ConcurrencyConflict when command is IRequest<Result<Hold>> => ConcurrencyConflictResults.Stale<Hold>(),
        ResultErrorCodes.ConcurrencyConflict => ConcurrencyConflictResults.Stale(),
        nameof(DocumentRevisionConflictException) => throw new DocumentRevisionConflictException(),
        nameof(DocumentBookingEligibilityConflictException) => throw new DocumentBookingEligibilityConflictException(),
        _ => throw new ArgumentOutOfRangeException(nameof(lostRace), lostRace, "Unsupported lost race.")
    };
}
