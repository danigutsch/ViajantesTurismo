using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Assertions on refused document operations.</summary>
internal static class DocumentResultAssertions
{
    /// <summary>Asserts a validation failure of exactly one field.</summary>
    /// <param name="result">The refused operation.</param>
    /// <param name="field">The field.</param>
    public static void ShouldBeInvalid<T>(this Result<T> result, string field)
        where T : notnull
    {
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    /// <summary>Asserts a conflict that carries the detail of the expected refusal.</summary>
    /// <param name="result">The refused operation.</param>
    /// <param name="refusal">The expected refusal.</param>
    public static void ShouldBeConflict<T>(this Result<T> result, Result refusal)
        where T : notnull
    {
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(refusal.ErrorDetails.ShouldNotBeNull().Detail);
    }

    /// <summary>Asserts a conflict that carries the detail of the expected refusal.</summary>
    /// <param name="result">The refused operation.</param>
    /// <param name="refusal">The expected refusal.</param>
    public static void ShouldBeConflict(this Result result, Result refusal)
    {
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(refusal.ErrorDetails.ShouldNotBeNull().Detail);
    }

    /// <summary>Asserts that every operation failed on exactly the given field.</summary>
    /// <param name="results">The refused operations.</param>
    /// <param name="field">The field.</param>
    public static void ShouldAllBeRefusedFor(this IEnumerable<Result> results, string field)
    {
        foreach (var result in results)
        {
            result.IsFailure.ShouldBeTrue();
            result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
        }
    }
}
