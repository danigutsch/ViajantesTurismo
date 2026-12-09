using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers the failure matchers endpoints use to turn a failed result into a response.</summary>
public sealed class AdminEndpointResultMatchingTests
{
    [Theory]
    [InlineData(ResultStatus.Conflict, "conflict")]
    [InlineData(ResultStatus.Invalid, "invalid")]
    public void A_conflict_or_validation_failure_selects_its_own_response(ResultStatus status, string expected)
    {
        // Arrange
        var failure = status == ResultStatus.Conflict
            ? Result.Conflict("Synthetic conflict.")
            : Result.Invalid("Synthetic detail.", "field", "Synthetic message.");

        // Act
        var response = AdminEndpointResults.MatchConflictValidationFailure(failure, () => "conflict", () => "invalid");

        // Assert
        response.ShouldBe(expected);
    }

    [Theory]
    [InlineData("conflict-validation")]
    [InlineData("not-found-conflict-validation")]
    [InlineData("not-found-validation")]
    public void A_failure_the_matcher_does_not_support_is_reported_instead_of_mapped(string matcher)
    {
        // Arrange
        var unsupported = Result.Unavailable("Synthetic outage.");
        Func<string> match = matcher switch
        {
            "conflict-validation" => () => AdminEndpointResults.MatchConflictValidationFailure(unsupported, () => "conflict", () => "invalid"),
            "not-found-conflict-validation" => () => AdminEndpointResults.MatchNotFoundConflictValidationFailure(
                unsupported, () => "not-found", () => "conflict", () => "invalid"),
            _ => () => AdminEndpointResults.MatchNotFoundValidationFailure(unsupported, () => "not-found", () => "invalid"),
        };

        // Act
        var exception = match.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Unsupported result status 'Unavailable'.");
    }

    [Theory]
    [InlineData(ResultStatus.NotFound, "not-found")]
    [InlineData(ResultStatus.Invalid, "invalid")]
    public void A_not_found_or_validation_failure_selects_its_own_response(ResultStatus status, string expected)
    {
        // Arrange
        var failure = status == ResultStatus.NotFound
            ? Result.NotFound("Synthetic absence.")
            : Result.Invalid("Synthetic detail.", "field", "Synthetic message.");

        // Act
        var narrow = AdminEndpointResults.MatchNotFoundValidationFailure(failure, () => "not-found", () => "invalid");
        var wide = AdminEndpointResults.MatchNotFoundConflictValidationFailure(failure, () => "not-found", () => "conflict", () => "invalid");

        // Assert
        narrow.ShouldBe(expected);
        wide.ShouldBe(expected);
    }
}
