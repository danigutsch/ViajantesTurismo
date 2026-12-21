using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Assertions on operations refused because one input field is invalid.</summary>
internal static class ValidationResultAssertions
{
    /// <summary>Asserts that the operation failed and reported exactly the given message for the field.</summary>
    /// <param name="result">The refused operation.</param>
    /// <param name="field">The field the refusal names.</param>
    /// <param name="message">The only message expected for the field.</param>
    public static void ShouldBeInvalidOn<TResult>(this TResult result, string field, string message)
        where TResult : IResultLike
    {
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()[field].ShouldBe([message]);
    }
}
