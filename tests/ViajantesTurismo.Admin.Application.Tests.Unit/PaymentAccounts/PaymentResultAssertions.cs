using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Assertions on how payment rules reject a request.</summary>
internal static class PaymentResultAssertions
{
    /// <summary>Asserts an invalid status whose validation errors name exactly the given fields.</summary>
    public static void ShouldBeInvalidFor(this Result result, params string[] fields)
    {
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(fields);
    }

    /// <summary>Asserts an invalid status whose validation errors name exactly the given fields.</summary>
    public static void ShouldBeInvalidFor<T>(this Result<T> result, params string[] fields) where T : notnull
    {
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(fields);
    }

    /// <summary>Asserts a failure, whatever its status, whose validation errors name exactly the given field.</summary>
    public static void ShouldFailFor<T>(this Result<T> result, string field) where T : notnull
    {
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }
}
