using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Assertions on Catalog tour aggregates and on the results of tour operations.</summary>
internal static class CatalogTourShouldExtensions
{
    /// <summary>Asserts that the tour holds no uncommitted event.</summary>
    internal static void ShouldHaveRecordedNothing(this CatalogTour tour) =>
        tour.GetUncommittedEvents().ShouldBeEmpty();

    /// <summary>Asserts that the result failed with the status and detail.</summary>
    internal static void ShouldFailWith<T>(this Result<T> result, ResultStatus status, string detail)
        where T : notnull
    {
        result.Status.ShouldBe(status);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(detail);
    }

    /// <summary>Asserts that the result failed with the status and detail.</summary>
    internal static void ShouldFailWith(this Result result, ResultStatus status, string detail)
    {
        result.Status.ShouldBe(status);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(detail);
    }

    /// <summary>Asserts that the result says the Catalog tour does not exist.</summary>
    internal static void ShouldBeTourNotFound<T>(this Result<T> result)
        where T : notnull =>
        result.ShouldFailWith(ResultStatus.NotFound, "The Catalog tour was not found.");
}
