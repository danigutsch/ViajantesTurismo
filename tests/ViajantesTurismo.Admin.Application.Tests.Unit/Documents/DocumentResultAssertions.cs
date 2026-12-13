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
}
