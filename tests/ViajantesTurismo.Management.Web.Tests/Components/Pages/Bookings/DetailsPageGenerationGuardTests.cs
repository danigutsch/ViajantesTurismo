using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageGenerationGuardTests : BunitContext
{
    [Fact]
    public async Task A_second_generate_click_while_the_draft_is_being_generated_requests_nothing_more()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bookings = new FakeBookingsApiClient();
        var documents = new FakeDocumentsApiClient();
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton(HeldApi.Create<IDocumentsApiClient>(documents, gate.Task));
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated) with
        {
            BookingId = booking.Id
        };
        bookings.AddBooking(booking);
        documents.GeneratedDocument = document;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));
        var generate = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Contains("Generate contract draft", StringComparison.Ordinal));
        var first = generate.ClickAsync();
        cut.WaitForAssertion(() => cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Contains("contract draft", StringComparison.OrdinalIgnoreCase)).HasAttribute("disabled").ShouldBeTrue());

        // Act
        await generate.ClickAsync();
        gate.SetResult();
        await first;

        // Assert
        documents.GenerationKeys.ShouldHaveSingleItem();
        this.GetNavigationManager().Uri.ShouldBe($"http://localhost/documents/{document.Id}");
    }
}
