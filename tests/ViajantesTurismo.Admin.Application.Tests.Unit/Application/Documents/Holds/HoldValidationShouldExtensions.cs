using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

/// <summary>Names what a rejected hold request must not reveal about its input.</summary>
internal static class HoldValidationShouldExtensions
{
    /// <summary>Asserts that neither the detail nor any validation message of a rejection contains the value.</summary>
    public static void ShouldNotEchoInValidation<T>(this Result<T> result, string value)
        where T : notnull
    {
        var errors = result.ErrorDetails.ShouldNotBeNull();
        var rendered = string.Concat(errors.Detail, string.Join(' ', errors.ValidationErrors.ShouldNotBeNull().SelectMany(pair => pair.Value)));
        rendered.ShouldNotContain(value, StringComparison.Ordinal);
    }
}
