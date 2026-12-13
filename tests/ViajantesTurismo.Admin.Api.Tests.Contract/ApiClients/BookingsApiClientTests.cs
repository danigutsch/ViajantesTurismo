using System.Diagnostics;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class BookingsApiClientTests
{
    [Fact]
    public async Task Get_booking_page_requests_the_selected_page_and_reads_overview_counts()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse(
                $$"""{"items":[{{AdminApiClientTestsHelpers.BookingJson}}],"counts":{"total":41,"pending":21,"confirmed":10,"completed":6,"cancelled":4} }""");
        });
        var client = new BookingsApiClient(httpClient);

        // Act
        var outcome = await client.GetBookingPage(2, BookingPageSort.TotalPrice, descending: true, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/bookings/page?page=2&sort=TotalPrice&descending=True");
        var page = outcome.Value.ShouldNotBeNull();
        page.Counts.ShouldBe(new BookingOverviewCountsDto(41, 21, 10, 6, 4));
        page.Items.ShouldHaveSingleItem().TourIdentifier.ShouldBe("TOUR-1");
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_booking_when_admin_API_returns_success()
    {
        var requestPath = string.Empty;
        var bookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse(AdminApiClientTestsHelpers.BookingJson);
        });
        var sut = new BookingsApiClient(httpClient);

        var outcome = await sut.GetBookingById(bookingId, TestContext.Current.CancellationToken);

        var booking = outcome.Value.ShouldNotBeNull();
        requestPath.ShouldBe("/api/v1/bookings/11111111-1111-1111-1111-111111111111");
        booking.CustomerName.ShouldBe("Ada Lovelace");
        booking.Links.ShouldBeNull();
        booking.RoomType.ShouldBe(RoomTypeDto.DoubleOccupancy);
        booking.PrincipalBikeType.ShouldBe(BikeTypeDto.Regular);
        booking.CompanionBikeType.ShouldBeNull();
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_null_when_admin_API_returns_not_found()
    {
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        var sut = new BookingsApiClient(httpClient);

        var outcome = await sut.GetBookingById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Get_booking_by_ID_returns_malformed_outcome_when_admin_API_returns_success_with_null_body()
    {
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new BookingsApiClient(httpClient);

        var outcome = await sut.GetBookingById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("tour")]
    [InlineData("customer")]
    public async Task Owner_history_pages_use_the_expected_window_and_typed_response(string owner)
    {
        // Arrange
        var requestPath = string.Empty;
        var ownerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        using var http = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse(
                $$"""{"items":[{{AdminApiClientTestsHelpers.BookingJson}}],"total":23}""");
        });
        var client = new BookingsApiClient(http);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = owner == "tour"
            ? await client.GetTourBookingPage(ownerId, 2, BookingPageSort.TotalPrice, descending: true, ct)
            : await client.GetCustomerBookingPage(ownerId, 2, BookingPageSort.TotalPrice, descending: true, ct);

        // Assert
        requestPath.ShouldBe($"/api/v1/bookings/{owner}/{ownerId}/page?page=2&sort=TotalPrice&descending=True");
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(23);
        page.Items.ShouldHaveSingleItem().CustomerName.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public async Task CreateBooking_posts_booking_and_returns_success_outcome()
    {
        // Arrange
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(System.Net.HttpStatusCode.Created)
            {
                Headers = { Location = new Uri("/api/v1/bookings/11111111-1111-1111-1111-111111111111", UriKind.Relative) }
            };
        });
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        requestMethod.ShouldBe(HttpMethods.Post);
        requestPath.ShouldBe("/api/v1/bookings");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Location.ShouldNotBeNull();
        outcome.Location.ToString().ShouldBe("/api/v1/bookings/11111111-1111-1111-1111-111111111111");
    }

    [Fact]
    public async Task CreateBooking_returns_validation_problem_outcome()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse(
                """
                {"errors":{"TourId":["The selected tour was not found."]}}
                """,
                System.Net.HttpStatusCode.BadRequest));
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull();
        outcome.ValidationErrors["TourId"][0].ShouldBe("The selected tour was not found.");
    }

    [Fact]
    public async Task CreateBooking_returns_status_outcome_for_conflict()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict));
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("discount", "PUT", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/discount")]
    [InlineData("details", "PUT", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/details")]
    [InlineData("notes", "PATCH", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/notes")]
    public async Task UpdateBooking_sends_expected_request(string updateKind, string expectedMethod, string expectedPath)
    {
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        var bookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
        });
        var sut = new BookingsApiClient(httpClient);

        if (updateKind == "discount")
        {
            var outcome = await sut.UpdateBookingDiscount(bookingId, AdminApiClientTestsHelpers.UpdateBookingDiscount(), TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }
        else if (updateKind == "details")
        {
            var outcome = await sut.UpdateBookingDetails(bookingId, AdminApiClientTestsHelpers.UpdateBookingDetails(), TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }
        else
        {
            var outcome = await sut.UpdateBookingNotes(bookingId, new UpdateBookingNotesDto { Notes = "Needs window seat" }, TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }

        requestMethod.ShouldBe(expectedMethod);
        requestPath.ShouldBe(expectedPath);
    }

    [Theory]
    [InlineData("cancel", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/cancel")]
    [InlineData("confirm", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/confirm")]
    [InlineData("complete", "/api/v1/bookings/11111111-1111-1111-1111-111111111111/complete")]
    public async Task Booking_command_posts_expected_request(string command, string expectedPath)
    {
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        var bookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
        });
        var sut = new BookingsApiClient(httpClient);

        if (command == "cancel")
        {
            var outcome = await sut.CancelBooking(bookingId, TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }
        else if (command == "confirm")
        {
            var outcome = await sut.ConfirmBooking(bookingId, TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }
        else
        {
            var outcome = await sut.CompleteBooking(bookingId, TestContext.Current.CancellationToken);
            outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        }

        requestMethod.ShouldBe(HttpMethods.Post);
        requestPath.ShouldBe(expectedPath);
    }

    [Fact]
    public async Task DeleteBooking_sends_delete_request()
    {
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        var bookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
        });
        var sut = new BookingsApiClient(httpClient);

        var outcome = await sut.DeleteBooking(bookingId, TestContext.Current.CancellationToken);

        requestMethod.ShouldBe(HttpMethods.Delete);
        requestPath.ShouldBe("/api/v1/bookings/11111111-1111-1111-1111-111111111111");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }
    [Fact]
    public async Task CreateBooking_logs_non_success_outcome_without_response_body()
    {
        // Arrange
        var logger = new RecordingLogger<BookingsApiClient>();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse("not json booking@example.test", System.Net.HttpStatusCode.BadRequest));
        var sut = new BookingsApiClient(httpClient, logger);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldBe("Booking create returned BadRequest with outcome MalformedBody.");
        entry.Message.Contains("booking@example.test", StringComparison.Ordinal).ShouldBeFalse();
        entry.State.Any(value => value.Value?.ToString()?.Contains("booking@example.test", StringComparison.Ordinal) == true).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateBooking_tags_its_activity_with_the_status_and_outcome()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = AdminContractsClientTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var rootActivity = AdminContractsClientTelemetryTestsHelpers.StartRootActivity();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict));
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        var activity = AdminContractsClientTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, "bookings.create");
        activity.Kind.ShouldBe(ActivityKind.Client);
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.api_area", "admin"));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.operation", "bookings.create"));
        activity.TagObjects.ShouldContain(new KeyValuePair<string, object?>("http.response.status_code", 409));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", "Conflict"));
    }

    [Fact]
    public async Task CreateBooking_reports_a_transport_failure_without_a_status()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = AdminContractsClientTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var rootActivity = AdminContractsClientTelemetryTestsHelpers.StartRootActivity();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var sut = new BookingsApiClient(httpClient);

        // Act
        var outcome = await sut.CreateBooking(AdminApiClientTestsHelpers.CreateBooking(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        var activity = AdminContractsClientTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, "bookings.create");
        activity.TagObjects.Any(tag => tag.Key == "http.response.status_code").ShouldBeFalse();
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", "TransportFailure"));
    }
}
