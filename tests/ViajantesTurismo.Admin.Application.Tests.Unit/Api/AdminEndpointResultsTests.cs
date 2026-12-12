using SharedKernel.Results;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api;

public class AdminEndpointResultsTests
{
    [Theory]
    [MemberData(nameof(NotFoundConflictFailures))]
    public void Match_not_found_conflict_failure_returns_mapped_result(Result result, string expected)
    {
        var response = AdminEndpointResults.MatchNotFoundConflictFailure(
            result,
            () => "not-found",
            () => "conflict");

        response.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(NotFoundConflictValidationFailures))]
    public void Match_not_found_conflict_validation_failure_returns_mapped_result(Result result, string expected)
    {
        var response = AdminEndpointResults.MatchNotFoundConflictValidationFailure(
            result,
            () => "not-found",
            () => "conflict",
            () => "invalid");

        response.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(NotFoundValidationFailures))]
    public void Match_not_found_validation_failure_returns_mapped_result(Result result, string expected)
    {
        var response = AdminEndpointResults.MatchNotFoundValidationFailure(
            result,
            () => "not-found",
            () => "invalid");

        response.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(ConflictValidationFailures))]
    public void Match_conflict_validation_failure_returns_mapped_result(Result result, string expected)
    {
        var response = AdminEndpointResults.MatchConflictValidationFailure(
            result,
            () => "conflict",
            () => "invalid");

        response.ShouldBe(expected);
    }

    [Fact]
    public void Match_not_found_conflict_failure_with_unsupported_status_throws()
    {
        Func<object?> action = () =>
            AdminEndpointResults.MatchNotFoundConflictFailure(
                Result.Ok(),
                () => "not-found",
                () => "conflict");
        var exception = action.ShouldThrow<InvalidOperationException>();

        exception.Message.ShouldBe("Unsupported result status 'Ok'.");
    }

    [Fact]
    public async Task Get_booking_response_when_booking_exists_returns_found_response()
    {
        var booking = DtoBuilders.BuildBookingDto();
        var queryService = new FakeQueryService(booking, null);

        var response = await AdminEndpointResults.GetBookingResponse(
            booking.Id,
            queryService,
            foundBooking => foundBooking.Id.ToString(),
            _ => "missing",
            CancellationToken.None);

        response.ShouldBe(booking.Id.ToString());
    }

    [Fact]
    public async Task Get_booking_response_when_booking_is_missing_returns_not_found_response()
    {
        var bookingId = Guid.CreateVersion7();
        var queryService = new FakeQueryService(null, null);

        var response = await AdminEndpointResults.GetBookingResponse(
            bookingId,
            queryService,
            foundBooking => foundBooking.Id.ToString(),
            missingBookingId => missingBookingId.ToString(),
            CancellationToken.None);

        response.ShouldBe(bookingId.ToString());
    }
    [Fact]
    public async Task Match_not_found_conflict_booking_response_when_result_succeeds_returns_found_response()
    {
        var booking = DtoBuilders.BuildBookingDto();
        var queryService = new FakeQueryService(booking, null);

        var response = await AdminEndpointResults.MatchNotFoundConflictBookingResponse(
            Result.Ok(),
            booking.Id,
            queryService,
            foundBooking => foundBooking.Id.ToString(),
            () => "not-found",
            () => "conflict",
            CancellationToken.None);

        response.ShouldBe(booking.Id.ToString());
    }

    [Fact]
    public async Task Match_not_found_conflict_validation_booking_response_when_result_is_invalid_returns_invalid_response()
    {
        var booking = DtoBuilders.BuildBookingDto();
        var queryService = new FakeQueryService(booking, null);

        var response = await AdminEndpointResults.MatchNotFoundConflictValidationBookingResponse(
            Result.Invalid("invalid", "field", "error"),
            booking.Id,
            queryService,
            foundBooking => foundBooking.Id.ToString(),
            () => "not-found",
            () => "conflict",
            () => "invalid",
            CancellationToken.None);

        response.ShouldBe("invalid");
    }

    [Fact]
    public async Task Match_not_found_validation_booking_response_when_query_misses_booking_returns_not_found_response()
    {
        var bookingId = Guid.CreateVersion7();
        var queryService = new FakeQueryService(null, null);

        var response = await AdminEndpointResults.MatchNotFoundValidationBookingResponse(
            Result.Ok(),
            bookingId,
            queryService,
            foundBooking => foundBooking.Id.ToString(),
            () => "not-found",
            () => "invalid",
            CancellationToken.None);

        response.ShouldBe("not-found");
    }

    public static TheoryData<Result, string> NotFoundConflictFailures =>
        new()
        {
            { Result.NotFound("missing"), "not-found" },
            { Result.Conflict("conflict"), "conflict" },
        };

    public static TheoryData<Result, string> NotFoundConflictValidationFailures =>
        new()
        {
            { Result.NotFound("missing"), "not-found" },
            { Result.Conflict("conflict"), "conflict" },
            { Result.Invalid("invalid", "field", "error"), "invalid" },
        };

    public static TheoryData<Result, string> NotFoundValidationFailures =>
        new()
        {
            { Result.NotFound("missing"), "not-found" },
            { Result.Invalid("invalid", "field", "error"), "invalid" },
        };

    public static TheoryData<Result, string> ConflictValidationFailures =>
        new()
        {
            { Result.Conflict("conflict"), "conflict" },
            { Result.Invalid("invalid", "field", "error"), "invalid" },
        };

}
