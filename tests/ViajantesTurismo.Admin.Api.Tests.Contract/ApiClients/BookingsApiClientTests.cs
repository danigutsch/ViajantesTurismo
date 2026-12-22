using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class BookingsApiClientTests
{
    private static readonly Guid BookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task Get_booking_page_requests_the_selected_page_and_reads_overview_counts()
    {
        // Arrange
        using var api = RecordedApi.Replying(
                $$"""{"items":[{{AdminApiClientTestsHelpers.BookingJson}}],"counts":{"total":41,"pending":21,"confirmed":10,"completed":6,"cancelled":4} }""");
        var client = new BookingsApiClient(api.Client);

        // Act
        var outcome = await client.GetBookingPage(2, BookingPageSort.TotalPrice, descending: true, TestContext.Current.CancellationToken);

        // Assert
        api.Path.ShouldBe("/api/v1/bookings/page?page=2&sort=TotalPrice&descending=True");
        var page = outcome.Value.ShouldNotBeNull();
        page.Counts.ShouldBe(new BookingOverviewCountsDto(41, 21, 10, 6, 4));
        page.Items.ShouldHaveSingleItem().TourIdentifier.ShouldBe("TOUR-1");
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_booking_when_admin_API_returns_success()
    {
        // Arrange
        using var api = RecordedApi.Replying(AdminApiClientTestsHelpers.BookingJson);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.GetBookingById(BookingId, TestContext.Current.CancellationToken);

        // Assert
        var booking = outcome.Value.ShouldNotBeNull();
        api.Path.ShouldBe("/api/v1/bookings/11111111-1111-1111-1111-111111111111");
        booking.CustomerName.ShouldBe("Ada Lovelace");
        booking.Links.ShouldBeNull();
        booking.RoomType.ShouldBe(RoomTypeDto.DoubleOccupancy);
        booking.PrincipalBikeType.ShouldBe(BikeTypeDto.Regular);
        booking.CompanionBikeType.ShouldBeNull();
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_null_when_admin_API_returns_not_found()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.GetBookingById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_malformed_outcome_when_admin_API_returns_success_with_null_body()
    {
        // Arrange
        using var api = RecordedApi.Replying("null");
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.GetBookingById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Theory]
    [InlineData("tour")]
    [InlineData("customer")]
    public async Task Owner_history_pages_use_the_expected_window_and_typed_response(string owner)
    {
        // Arrange
        var ownerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        using var api = RecordedApi.Replying(
            $$"""{"items":[{{AdminApiClientTestsHelpers.BookingJson}}],"total":23}""");
        var client = new BookingsApiClient(api.Client);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = owner == "tour"
            ? await client.GetTourBookingPage(ownerId, 2, BookingPageSort.TotalPrice, descending: true, ct)
            : await client.GetCustomerBookingPage(ownerId, 2, BookingPageSort.TotalPrice, descending: true, ct);

        // Assert
        api.Path.ShouldBe($"/api/v1/bookings/{owner}/{ownerId}/page?page=2&sort=TotalPrice&descending=True");
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(23);
        page.Items.ShouldHaveSingleItem().CustomerName.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public async Task CreateBooking_posts_booking_and_returns_success_outcome()
    {
        // Arrange
        var location = new Uri("/api/v1/bookings/11111111-1111-1111-1111-111111111111", UriKind.Relative);
        using var api = RecordedApi.Creating(location);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/bookings");
        outcome.ShouldBeCreated(location);
    }

    [Fact]
    public async Task CreateBooking_returns_validation_problem_outcome()
    {
        // Arrange
        using var api = RecordedApi.Replying(
            """
            {"errors":{"TourId":["The selected tour was not found."]}}
            """,
            HttpStatusCode.BadRequest);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBeValidationProblem("TourId", "The selected tour was not found.");
    }

    [Fact]
    public async Task CreateBooking_returns_status_outcome_for_conflict()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.Conflict);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBeRefused(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("discount", "PUT", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/discount")]
    [InlineData("details", "PUT", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/details")]
    [InlineData("notes", "PATCH", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/notes")]
    public async Task UpdateBooking_sends_expected_request(string updateKind, string expectedMethod, string expectedPath)
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.OK);
        var sut = new BookingsApiClient(api.Client);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = updateKind switch
        {
            "discount" => await sut.UpdateBookingDiscount(BookingId, AdminApiClientTestsHelpers.UpdateBookingDiscount(), ct),
            "details" => await sut.UpdateBookingDetails(BookingId, AdminApiClientTestsHelpers.UpdateBookingDetails(), ct),
            _ => await sut.UpdateBookingNotes(BookingId, new UpdateBookingNotesDto { Notes = "Needs window seat" }, ct),
        };

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        api.Request.ShouldBe($"{expectedMethod} {expectedPath}");
    }

    [Theory]
    [InlineData("cancel", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/cancel")]
    [InlineData("confirm", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/confirm")]
    [InlineData("complete", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/complete")]
    public async Task Booking_command_posts_expected_request(string command, string expectedPath)
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.OK);
        var sut = new BookingsApiClient(api.Client);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = command switch
        {
            "cancel" => await sut.CancelBooking(BookingId, ct),
            "confirm" => await sut.ConfirmBooking(BookingId, ct),
            _ => await sut.CompleteBooking(BookingId, ct),
        };

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        api.Request.ShouldBe($"POST {expectedPath}");
    }

    [Fact]
    public async Task DeleteBooking_sends_delete_request()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.DeleteBooking(BookingId, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("DELETE /api/v1/bookings/11111111-1111-1111-1111-111111111111");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task CreateBooking_logs_non_success_outcome_without_response_body()
    {
        // Arrange
        var logger = new RecordingLogger<BookingsApiClient>();
        using var api = RecordedApi.Replying("not json booking@example.test", HttpStatusCode.BadRequest);
        var sut = new BookingsApiClient(api.Client, logger);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.ShouldBeWarning("Booking create returned BadRequest with outcome MalformedBody.");
        entry.ShouldNotLog("booking@example.test");
    }

    [Fact]
    public async Task CreateBooking_tags_its_activity_with_the_status_and_outcome()
    {
        // Arrange
        using var activities = new ClientActivityRecording();
        using var api = RecordedApi.Replying(HttpStatusCode.Conflict);
        var sut = new BookingsApiClient(api.Client);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        activities.Of("bookings.create").ShouldBeClientCall("bookings.create", 409, "Conflict");
    }

    [Fact]
    public async Task CreateBooking_reports_a_transport_failure_without_a_status()
    {
        // Arrange
        using var activities = new ClientActivityRecording();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        activities.Of("bookings.create").ShouldReportOutcomeWithoutStatus("TransportFailure");
    }
}
