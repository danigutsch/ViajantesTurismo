using SharedKernel.Results;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Assertions on the results that two racing payment commands returned.</summary>
internal static class PaymentRaceShouldExtensions
{
    /// <summary>Asserts that exactly one of the commands succeeded and exactly one failed.</summary>
    public static void ShouldHaveOneSuccessAndOneFailure(this IReadOnlyCollection<Result<Guid>> results)
    {
        results.Count(result => result.IsSuccess).ShouldBe(1);
        results.Count(result => result.IsFailure).ShouldBe(1);
    }

    /// <summary>Asserts that exactly one of the commands succeeded and the only failure is a concurrency conflict.</summary>
    public static void ShouldHaveOneSuccessAndOneConcurrencyConflict(this IReadOnlyCollection<Result<Guid>> results)
    {
        results.Count(result => result.IsSuccess).ShouldBe(1);
        var conflict = results.Where(result => result.IsFailure).ShouldHaveSingleItem();
        conflict.ErrorDetails.ShouldNotBeNull().Code.ShouldBe(ResultErrorCodes.ConcurrencyConflict);
    }
}
