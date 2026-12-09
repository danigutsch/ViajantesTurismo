using Microsoft.AspNetCore.Http;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Api;
using static ViajantesTurismo.Admin.UnitTests.Api.ResultExtensionsResponseMappingTestHelpers;

namespace ViajantesTurismo.Admin.UnitTests.Api;

/// <summary>Covers problem responses built from a failed result that carries no error details.</summary>
public sealed class ResultExtensionsMissingDetailTests
{
    [Fact]
    public void ToNotFound_when_the_failure_has_no_error_details_returns_a_problem_without_detail()
    {
        // Arrange
        var plain = CreateMalformedFailureResult(ResultStatus.NotFound, null);
        var generic = CreateMalformedFailureResult<string>(ResultStatus.NotFound, null, null);

        // Act
        var plainResponse = plain.ToNotFound();
        var genericResponse = generic.ToNotFound();

        // Assert
        var plainProblem = plainResponse.Value.ShouldNotBeNull();
        plainProblem.Detail.ShouldBeNull();
        plainProblem.Title.ShouldBe("Resource Not Found");
        plainProblem.Status.ShouldBe(StatusCodes.Status404NotFound);
        var genericProblem = genericResponse.Value.ShouldNotBeNull();
        genericProblem.Detail.ShouldBeNull();
        genericProblem.Status.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public void ToConflict_when_the_failure_has_no_error_details_returns_a_problem_without_detail()
    {
        // Arrange
        var plain = CreateMalformedFailureResult(ResultStatus.Conflict, null);
        var generic = CreateMalformedFailureResult<string>(ResultStatus.Conflict, null, null);

        // Act
        var plainResponse = plain.ToConflict();
        var genericResponse = generic.ToConflict();

        // Assert
        var plainProblem = plainResponse.Value.ShouldNotBeNull();
        plainProblem.Detail.ShouldBeNull();
        plainProblem.Title.ShouldBe("Conflict");
        plainProblem.Status.ShouldBe(StatusCodes.Status409Conflict);
        var genericProblem = genericResponse.Value.ShouldNotBeNull();
        genericProblem.Detail.ShouldBeNull();
        genericProblem.Status.ShouldBe(StatusCodes.Status409Conflict);
    }
}
