using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Assertions on the validation errors that a failed result reports.</summary>
internal static class ResultErrorValidationAssertions
{
    /// <summary>Requires error details whose validation errors include the field.</summary>
    /// <param name="error">The error details of the failed result.</param>
    /// <param name="field">The case-sensitive field name the caller must be told about.</param>
    public static void ShouldHaveValidationErrorFor(this ResultError? error, string field)
    {
        var validationErrors = error.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(field).ShouldBeTrue();
    }
}
