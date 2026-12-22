using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

/// <summary>Assertions on the errors that two racing commands returned.</summary>
internal static class CommandRaceShouldExtensions
{
    /// <summary>Asserts that exactly one command succeeded and the other failed as stale.</summary>
    public static void ShouldHaveOneWinnerAndOneStaleConflict(this IReadOnlyCollection<ResultError?> errors)
    {
        errors.Where(static error => error is null).ShouldHaveSingleItem();
        errors.Where(static error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
    }
}
