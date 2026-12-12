using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class ToastNotificationTests : BunitContext
{
    private readonly ManualTimeProvider _clock = new();

    public ToastNotificationTests()
    {
        Services.AddSingleton<TimeProvider>(_clock);
    }

    [Fact]
    public void Toast_notification_should_not_render_when_no_toasts_are_shown()
    {
        // Act
        var cut = Render<ToastNotification>();

        // Assert
        var toastContainers = cut.FindAll(".toast-container");
        toastContainers.ShouldBeEmpty();
    }

    [Fact]
    public void Toast_notification_should_render_toast_container_when_success_toast_is_shown()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Operation completed successfully"));

        // Assert
        var toastContainer = cut.Find(".toast-container");
        _ = toastContainer.ShouldNotBeNull();
        toastContainer.ClassList.ShouldContain("position-fixed");
        toastContainer.ClassList.ShouldContain("top-0");
        toastContainer.ClassList.ShouldContain("end-0");
    }

    [Fact]
    public void Toast_notification_should_display_success_message()
    {
        // Arrange
        const string successMessage = "Customer created successfully!";
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess(successMessage));

        // Assert
        var toastBody = cut.Find(".toast-body");
        toastBody.TextContent.Trim().ShouldBe(successMessage);
    }

    [Fact]
    public void Toast_notification_should_display_error_message()
    {
        // Arrange
        const string errorMessage = "Failed to save customer";
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowError(errorMessage));

        // Assert
        var toastBody = cut.Find(".toast-body");
        toastBody.TextContent.Trim().ShouldBe(errorMessage);
    }

    [Fact]
    public void Toast_notification_should_apply_success_header_class()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Success!"));

        // Assert
        var toastHeader = cut.Find(".toast-header");
        toastHeader.ClassList.ShouldContain("bg-success");
        toastHeader.ClassList.ShouldContain("text-white");
    }

    [Fact]
    public void Toast_notification_should_apply_error_header_class()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowError("Error!"));

        // Assert
        var toastHeader = cut.Find(".toast-header");
        toastHeader.ClassList.ShouldContain("bg-danger");
        toastHeader.ClassList.ShouldContain("text-white");
    }

    [Fact]
    public void Toast_notification_should_display_success_icon()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Success!"));

        // Assert
        var icon = cut.Find(".toast-header i");
        icon.ClassList.ShouldContain("bi-check-circle-fill");
    }

    [Fact]
    public void Toast_notification_should_display_error_icon()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowError("Error!"));

        // Assert
        var icon = cut.Find(".toast-header i");
        icon.ClassList.ShouldContain("bi-exclamation-triangle-fill");
    }

    [Fact]
    public void Toast_notification_should_display_success_title()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));

        // Assert
        var title = cut.Find(".toast-header strong");
        title.TextContent.ShouldBe("Success");
    }

    [Fact]
    public void Toast_notification_should_display_error_title()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowError("Message"));

        // Assert
        var title = cut.Find(".toast-header strong");
        title.TextContent.ShouldBe("Error");
    }

    [Fact]
    public void Toast_notification_should_render_close_button()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));

        // Assert
        var closeButton = cut.Find(".toast-header .btn-close");
        _ = closeButton.ShouldNotBeNull();
    }

    [Fact]
    public void Toast_notification_should_remove_toast_when_close_button_is_clicked()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));

        // Act
        var closeButton = cut.Find(".toast-header .btn-close");
        closeButton.Click();

        // Assert
        cut.WaitForAssertion(() => cut.FindAll(".toast").ShouldBeEmpty());
    }

    [Fact]
    public void Toast_notification_should_display_multiple_toasts()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() =>
        {
            cut.Instance.ShowSuccess("First message");
            cut.Instance.ShowError("Second message");
        });

        // Assert
        var toasts = cut.FindAll(".toast");
        toasts.Count.ShouldBe(2);
    }

    [Fact]
    public void Toast_notification_should_display_messages_in_correct_order()
    {
        // Arrange
        var cut = Render<ToastNotification>();

        // Act
        cut.InvokeAsync(() =>
        {
            cut.Instance.ShowSuccess("First");
            cut.Instance.ShowError("Second");
        });

        // Assert
        var toastBodies = cut.FindAll(".toast-body");
        toastBodies[0].TextContent.Trim().ShouldBe("First");
        toastBodies[1].TextContent.Trim().ShouldBe("Second");
    }

    [Fact]
    public void A_success_toast_stays_until_the_clock_reaches_five_seconds()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));

        // Act
        _clock.Advance(TimeSpan.FromMilliseconds(4999));

        // Assert
        cut.FindAll(".toast").Count.ShouldBe(1);
    }

    [Fact]
    public void A_success_toast_is_dismissed_when_the_clock_reaches_five_seconds()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));

        // Act
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Assert
        cut.WaitForAssertion(() => cut.FindAll(".toast").ShouldBeEmpty());
    }

    [Fact]
    public void An_error_toast_outlives_a_success_toast_shown_at_the_same_time()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        cut.InvokeAsync(() =>
        {
            cut.Instance.ShowSuccess("Saved");
            cut.Instance.ShowError("Failed");
        });

        // Act
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Assert
        cut.WaitForAssertion(() => cut.FindAll(".toast-body").ShouldHaveSingleItem().TextContent.Trim().ShouldBe("Failed"));
    }

    [Fact]
    public void Closing_a_toast_cancels_its_dismiss_timer()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        cut.InvokeAsync(() => cut.Instance.ShowSuccess("Message"));
        var scheduledWhileShown = _clock.ScheduledTimerCount;

        // Act
        cut.Find(".toast-header .btn-close").Click();

        // Assert
        scheduledWhileShown.ShouldBe(1);
        _clock.ScheduledTimerCount.ShouldBe(0);
    }

    [Fact]
    public async Task Disposing_the_notifications_cancels_pending_dismiss_timers()
    {
        // Arrange
        var cut = Render<ToastNotification>();
        await cut.InvokeAsync(() =>
        {
            cut.Instance.ShowSuccess("First");
            cut.Instance.ShowError("Second");
        });
        var scheduledWhileShown = _clock.ScheduledTimerCount;

        // Act
        await DisposeComponentsAsync();

        // Assert
        scheduledWhileShown.ShouldBe(2);
        _clock.ScheduledTimerCount.ShouldBe(0);
    }
}
