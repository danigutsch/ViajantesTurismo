using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPageLeavingTests : BunitContext
{
    private readonly FakeBookingsApiClient _bookings = new();
    private readonly ManualTimeProvider _clock = new();

    public EditPageLeavingTests()
    {
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        Services.AddSingleton<TimeProvider>(_clock);
    }

    [Fact]
    public async Task A_save_that_ends_after_staff_left_the_page_does_not_redirect_them()
    {
        // Arrange
        var booking = BuildBookingDto(notes: "Old notes");
        _bookings.AddBooking(booking);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _bookings.SetUpdateBookingNotesGate(gate.Task);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForElement("#notes").ChangeAsync(new ChangeEventArgs { Value = "New notes" });
        var saving = cut.Find("form").SubmitAsync();
        var navigation = this.GetNavigationManager();
        navigation.NavigateTo("/tours");
        await DisposeComponentsAsync();

        // Act
        gate.SetResult();
        var ended = await Task.WhenAny(saving, Task.Delay(TimeSpan.FromSeconds(2), Xunit.TestContext.Current.CancellationToken));
        _clock.Advance(TimeSpan.FromSeconds(3));
        await saving;

        // Assert
        navigation.Uri.ShouldEndWith("/tours", StringComparison.Ordinal);
        ended.ShouldBeSameAs(saving);
    }
}
