using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using PhotoCredits = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PhotoCredits;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class PhotoCreditsPageTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();
    private readonly FakePhotoCreditsApiClient creditsApi = new();
    private readonly Guid imageId = Guid.CreateVersion7();

    public PhotoCreditsPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
        Services.AddSingleton<ICatalogPhotoCreditsApiClient>(creditsApi);
        catalogApi.Images = [new CatalogMediaImageDto { Id = imageId, AltText = "Riders on the ridge", Caption = "Sunset over the ridge", ResponsiveVariants = [] }];
    }

    [Fact]
    public async Task A_sole_admin_records_approves_publishes_and_withdraws_a_credit()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });
        await cut.Find("#creatorKind").ChangeAsync(new ChangeEventArgs { Value = nameof(CatalogPhotoCreditCreatorKind.Person) });
        await cut.Find("#workTitle").ChangeAsync(new ChangeEventArgs { Value = "Por do sol na Serra" });
        await cut.Find("#sourceUrl").ChangeAsync(new ChangeEventArgs { Value = "https://archive.example.org/photos/serra" });
        await cut.Find("#license").ChangeAsync(new ChangeEventArgs { Value = nameof(CatalogPhotoCreditLicense.CcBy) });
        await cut.Find("#licenseTermsUrl").ChangeAsync(new ChangeEventArgs { Value = "https://creativecommons.org/licenses/by/4.0/" });

        // Act
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());
        await cut.Find("#approve-credit").ClickAsync(new MouseEventArgs());
        await cut.Find("#publish-credit").ClickAsync(new MouseEventArgs());
        var publishedStatus = cut.Find("#credit-status").TextContent;
        await cut.Find("#withdraw-credit").ClickAsync(new MouseEventArgs());

        // Assert
        var recorded = creditsApi.LastRecordedCredit.ShouldNotBeNull();
        recorded.CreatorName.ShouldBe("Ana Silva");
        recorded.CreatorKind.ShouldBe(CatalogPhotoCreditCreatorKind.Person);
        recorded.WorkTitle.ShouldBe("Por do sol na Serra");
        recorded.SourceUrl.ShouldBe(new Uri("https://archive.example.org/photos/serra"));
        recorded.License.ShouldBe(CatalogPhotoCreditLicense.CcBy);
        publishedStatus.ShouldContain("Published", StringComparison.Ordinal);
        cut.Find("#credit-status").TextContent.ShouldContain("Withdrawn", StringComparison.Ordinal);
        cut.FindAll("#withdraw-credit").ShouldBeEmpty();
        cut.FindAll("table tbody tr").Count.ShouldBe(4);
        cut.Markup.ShouldContain("Credit withdrawn from the Gallery.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unrecorded_photo_opens_an_empty_credit_form()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("li button").ClickAsync(new MouseEventArgs());

        // Assert
        cut.Find("#credit-heading").TextContent.ShouldContain("Sunset over the ridge", StringComparison.Ordinal);
        cut.Find("#credit-status").TextContent.ShouldContain("Not recorded", StringComparison.Ordinal);
        var creatorName = cut.Find("#creatorName").GetAttribute("value") ?? string.Empty;
        creatorName.ShouldBeEmpty();
        cut.Find("#record-credit").HasAttribute("disabled").ShouldBeTrue();
        cut.FindAll("#approve-credit").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_relative_source_address_is_reported_without_saving()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });
        await cut.Find("#sourceUrl").ChangeAsync(new ChangeEventArgs { Value = "photos/serra" });

        // Act
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());

        // Assert
        creditsApi.LastRecordedCredit.ShouldBeNull();
        cut.Find(".alert-danger").TextContent.ShouldContain("source address", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_rejected_credit_shows_the_field_guidance()
    {
        // Arrange
        creditsApi.FailChangesWith = HttpOutcomeKind.ValidationProblem;
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });

        // Act
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldContain("Check the credit fields", StringComparison.Ordinal);
        cut.Find("#credit-status").TextContent.ShouldContain("Not recorded", StringComparison.Ordinal);
    }

    [Fact]
    public void A_tour_without_photos_says_so()
    {
        // Arrange
        catalogApi.Images = [];

        // Act
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Find(".alert-info").TextContent.ShouldContain("no photos", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_credit_that_cannot_be_loaded_is_reported()
    {
        // Arrange
        creditsApi.FailReadsWith = HttpOutcomeKind.TransportFailure;
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("li button").ClickAsync(new MouseEventArgs());

        // Assert
        cut.FindAll(".alert-danger").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_recorded_credit_with_terms_is_shown_for_editing()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });
        await cut.Find("#licenseTermsUrl").ChangeAsync(new ChangeEventArgs { Value = "https://creativecommons.org/licenses/by/4.0/" });
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());

        // Act
        await cut.Find("li button").ClickAsync(new MouseEventArgs());

        // Assert
        cut.Find("#licenseTermsUrl").GetAttribute("value").ShouldBe("https://creativecommons.org/licenses/by/4.0/");
        cut.Find("#credit-status").TextContent.ShouldContain("Recorded", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unreadable_terms_address_is_reported_without_saving()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });
        await cut.Find("#licenseTermsUrl").ChangeAsync(new ChangeEventArgs { Value = "terms page" });

        // Act
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());

        // Assert
        creditsApi.LastRecordedCredit.ShouldBeNull();
        cut.Find(".alert-danger").TextContent.ShouldContain("terms address", StringComparison.Ordinal);
    }
}
