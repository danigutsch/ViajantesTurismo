using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Named expectations about a customer row that the import refused to map.</summary>
internal static class CustomerMappingAssertions
{
    /// <summary>Asserts that the row was refused with validation errors and returns them, by field.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ShouldFailWithValidationErrors(this Result<Customer> result)
    {
        result.IsFailure.ShouldBeTrue();
        return result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
    }

    /// <summary>Asserts that the row was refused with the message as its detail and as the only message of the field.</summary>
    public static void ShouldBeRefusedForField(this Result<Customer> result, string field, string message)
    {
        result.IsFailure.ShouldBeTrue();
        var details = result.ErrorDetails.ShouldNotBeNull();
        details.Detail.ShouldBe(message);
        var validationErrors = details.ValidationErrors.ShouldNotBeNull();
        validationErrors.TryGetValue(field, out var messages).ShouldBeTrue();
        messages.ShouldBe([message]);
    }
}
