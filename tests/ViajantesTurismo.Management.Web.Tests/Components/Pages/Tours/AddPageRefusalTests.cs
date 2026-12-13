using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class AddPageRefusalTests : BunitContext
{
    private readonly FakeToursApiClient toursApi = new();

    public AddPageRefusalTests()
    {
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IToursApiClient>(toursApi);
    }

    [Theory]
    [InlineData(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict)]
    [InlineData(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.InternalServerError)]
    public async Task A_tour_the_API_refuses_is_not_reported_as_created(HttpOutcomeKind kind, HttpStatusCode status)
    {
        // Arrange
        toursApi.SetCreateTourOutcome(new HttpOutcome { Kind = kind, StatusCode = status });
        var cut = Render<Add>();
        await cut.Find("input#identifier").ChangeAsync("CUBA2024");
        await cut.Find("input#name").ChangeAsync("Cuba Adventure");
        await cut.Find("input#price").ChangeAsync("1500");
        await cut.Find("input#singleRoom").ChangeAsync("200");
        await cut.Find("input#regularBike").ChangeAsync("50");
        await cut.Find("input#eBike").ChangeAsync("100");
        await cut.Find("textarea#services").ChangeAsync("Hotel");
        await cut.Find("input#minCustomers").ChangeAsync("5");
        await cut.Find("input#maxCustomers").ChangeAsync("15");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.WaitForAssertion(() => cut.Find(".alert-danger").TextContent.Trim()
            .ShouldBe("We couldn't create the tour right now. Please try again."));
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_missing_value_is_reported_next_to_its_control()
    {
        // Arrange
        var cut = Render<Add>();

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("#services").GetAttribute("aria-describedby").ShouldBe("services-help services-error");
        cut.Find("#services-error").TextContent.ShouldBe("The Included Services field is required.");
    }
}
