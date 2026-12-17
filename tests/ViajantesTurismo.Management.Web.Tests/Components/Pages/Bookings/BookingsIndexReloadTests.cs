using System.Net;
using Microsoft.AspNetCore.Components.QuickGrid;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Index = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Index;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingsIndexReloadTests : BunitContext
{
    private readonly FakeBookingsApiClient bookingsApi = new();

    public BookingsIndexReloadTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<IBookingsApiClient>(bookingsApi);
        Services.AddSingleton<IToursApiClient>(new FakeToursApiClient());
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
    }

    [Fact]
    public async Task Sorting_refreshes_the_totals_when_bookings_changed_meanwhile()
    {
        // Arrange
        bookingsApi.AddBooking(BuildBookingDto());
        var cut = Render<Index>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Total: 1", StringComparison.Ordinal));
        bookingsApi.AddBooking(BuildBookingDto());
        var grid = cut.FindComponent<QuickGrid<GetBookingDto>>().Instance;
        var column = cut.FindComponents<TemplateColumn<GetBookingDto>>()
            .ShouldHaveSingleItem(candidate => candidate.Instance.Title == "Tour").Instance;

        // Act
        await cut.InvokeAsync(() => grid.SortByColumnAsync(column, SortDirection.Descending));

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Total: 2", StringComparison.Ordinal));
        bookingsApi.PageRequests[^1].ShouldBe((1, BookingPageSort.TourName, true));
    }

    [Fact]
    public async Task Sorting_refreshes_the_status_counts_when_only_a_status_changed_meanwhile()
    {
        // Arrange
        var booking = BuildBookingDto();
        bookingsApi.AddBooking(booking);
        var cut = Render<Index>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Confirmed: 0", StringComparison.Ordinal));
        await bookingsApi.ConfirmBooking(booking.Id, Xunit.TestContext.Current.CancellationToken);
        var grid = cut.FindComponent<QuickGrid<GetBookingDto>>().Instance;
        var column = cut.FindComponents<TemplateColumn<GetBookingDto>>()
            .ShouldHaveSingleItem(candidate => candidate.Instance.Title == "Tour").Instance;

        // Act
        await cut.InvokeAsync(() => grid.SortByColumnAsync(column, SortDirection.Descending));

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Confirmed: 1", StringComparison.Ordinal));
        bookingsApi.PageRequests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_refused_reload_replaces_the_list_with_an_error()
    {
        // Arrange
        bookingsApi.AddBooking(BuildBookingDto());
        var cut = Render<Index>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Total: 1", StringComparison.Ordinal));
        var grid = cut.FindComponent<QuickGrid<GetBookingDto>>().Instance;
        var column = cut.FindComponents<TemplateColumn<GetBookingDto>>()
            .ShouldHaveSingleItem(candidate => candidate.Instance.Title == "Tour").Instance;
        bookingsApi.SetGetBookingPageOutcome(HttpOutcomeMapper.Status<GetBookingPageDto>(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden));

        // Act
        await cut.InvokeAsync(() => grid.SortByColumnAsync(column, SortDirection.Ascending));

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']"));
        cut.Find("[role='alert']").TextContent.ShouldContain("We couldn't load bookings right now. Please try again.", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Total: 1", StringComparison.Ordinal);
    }
}
