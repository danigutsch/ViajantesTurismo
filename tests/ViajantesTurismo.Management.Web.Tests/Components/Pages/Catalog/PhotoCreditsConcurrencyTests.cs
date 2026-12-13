using SharedKernel.Testing;
using PhotoCredits = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PhotoCredits;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Covers credit changes that meet another version of the credit.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PhotoCreditsConcurrencyTests : BunitContext
{
    private const string Open = "li button";
    private const string Record = "#record-credit";
    private const string Approve = "#approve-credit";
    private const string Changed = "The credit of this photo was changed after you opened it. Nothing was saved, and your text is still here.";

    private readonly FakePhotoCreditsApiClient credits = new();
    private readonly Guid imageId = Guid.CreateVersion7();

    /// <summary>Registers the fake APIs with one photo.</summary>
    public PhotoCreditsConcurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICatalogToursApiClient>(new FakeCatalogToursApiClient
        {
            Images = [new CatalogMediaImageDto { Id = imageId, AltText = "Riders on the ridge", ResponsiveVariants = [] }]
        });
        Services.AddSingleton<ICatalogPhotoCreditsApiClient>(credits);
    }

    [Theory]
    [InlineData(Record)]
    [InlineData(Approve)]
    public async Task A_credit_that_someone_else_changed_is_shown_and_not_overwritten(string button)
    {
        // Arrange
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "First name" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto
        {
            CreatorName = "Their name",
            WorkTitle = "Their title",
            SourceUrl = new Uri("https://archive.example.org/theirs"),
            License = CatalogPhotoCreditLicense.CcBy,
            LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/")
        });

        // Act
        await cut.Find(button).ClickAsync();

        // Assert
        var alert = cut.FindAll("[role='alert']").ShouldHaveSingleItem();
        alert.TextContent.ShouldContain(Changed, StringComparison.Ordinal);
        alert.TextContent.ShouldContain("Their title", StringComparison.Ordinal);
        alert.TextContent.ShouldContain("https://archive.example.org/theirs", StringComparison.Ordinal);
        alert.TextContent.ShouldContain("https://creativecommons.org/licenses/by/4.0/", StringComparison.Ordinal);
        cut.Find("#currentCreatorName").TextContent.ShouldBe("Their name");
        cut.Find("#creatorName").GetAttribute("value").ShouldBe("My name");
        credits.StoredCredit(imageId).Credit.CreatorName.ShouldBe("Their name");
        credits.StoredCredit(imageId).Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
    }

    [Fact]
    public async Task A_second_save_replaces_the_credit_that_the_page_showed()
    {
        // Arrange
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "First name" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "Their name" });
        await cut.Find(Record).ClickAsync();

        // Act
        await cut.Find(Record).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        credits.StoredCredit(imageId).Credit.CreatorName.ShouldBe("My name");
        credits.SentEntityTags.ShouldBe(["\"1\"", "\"2\""]);
    }

    [Fact]
    public async Task The_administrator_can_take_the_current_credit_over()
    {
        // Arrange
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "First name" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");
        credits.Store(imageId, CatalogPhotoCreditStatus.Approved, new CatalogPhotoCreditDto { CreatorName = "Their name" });
        await cut.Find(Record).ClickAsync();

        // Act
        await cut.Find("[role='alert'] button").ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("#creatorName").GetAttribute("value").ShouldBe("Their name");
        cut.Find("#credit-status").TextContent.ShouldBe("Status: Approved");
    }

    [Fact]
    public async Task A_first_credit_that_someone_else_recorded_meanwhile_is_shown_and_not_overwritten()
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "Their name" });

        // Act
        await cut.Find(Record).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldHaveSingleItem().TextContent.ShouldContain(Changed, StringComparison.Ordinal);
        cut.Find("#currentCreatorName").TextContent.ShouldBe("Their name");
        cut.Find("#creatorName").GetAttribute("value").ShouldBe("My name");
        credits.StoredCredit(imageId).Credit.CreatorName.ShouldBe("Their name");
    }

    [Theory]
    [InlineData("My name")]
    [InlineData("My later name")]
    public async Task A_first_credit_sent_again_after_a_lost_reply_is_saved(string secondName)
    {
        // Arrange
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");
        credits.LoseNextReply = true;
        await cut.Find(Record).ClickAsync();
        var lost = cut.FindAll("[role='alert']").Count;
        await cut.Find("#creatorName").ChangeAsync(secondName);

        // Act
        await cut.Find(Record).ClickAsync();

        // Assert
        lost.ShouldBe(1);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("[role='status']").TextContent.ShouldContain("Credit saved.", StringComparison.Ordinal);
        credits.StoredCredit(imageId).Credit.CreatorName.ShouldBe(secondName);
        cut.Find("#credit-status").TextContent.ShouldBe("Status: Recorded");
    }

    [Fact]
    public async Task An_approval_sent_again_after_a_lost_reply_is_reported_as_approved()
    {
        // Arrange
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "First name" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        credits.LoseNextReply = true;
        await cut.Find(Approve).ClickAsync();

        // Act
        await cut.Find(Approve).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("[role='status']").TextContent.ShouldBe("Credit approved.");
        cut.Find("#credit-status").TextContent.ShouldBe("Status: Approved");
        credits.StoredCredit(imageId).Audit.Count.ShouldBe(2);
    }

    [Fact]
    public async Task An_approval_keeps_the_text_that_is_typed_and_not_saved()
    {
        // Arrange
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = "First name" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find(Open).ClickAsync();
        await cut.Find("#creatorName").ChangeAsync("My name");

        // Act
        await cut.Find(Approve).ClickAsync();

        // Assert
        cut.Find("#credit-status").TextContent.ShouldBe("Status: Approved");
        cut.Find("#creatorName").GetAttribute("value").ShouldBe("My name");
        credits.StoredCredit(imageId).Credit.CreatorName.ShouldBe("First name");
    }
}
