using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Assertions on how a tour refuses a booking request or a booking change.</summary>
internal static class TourBookingRefusalAssertions
{
    /// <summary>Asserts that the tour refused with the status and an error detail that contains the fragment.</summary>
    public static void ShouldBeRefusedWithDetail<T>(this Result<T> result, ResultStatus status, string detailFragment)
        where T : notnull
    {
        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(status);
        result.ErrorDetails.ShouldNotBeNull();
        result.ErrorDetails.Detail.ShouldContain(detailFragment, StringComparison.Ordinal);
    }

    /// <summary>Asserts that the tour refused with the status and an error detail that contains the fragment.</summary>
    public static void ShouldBeRefusedWithDetail(this Result result, ResultStatus status, string detailFragment)
    {
        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(status);
        result.ErrorDetails.ShouldNotBeNull();
        result.ErrorDetails.Detail.ShouldContain(detailFragment, StringComparison.Ordinal);
    }
}
