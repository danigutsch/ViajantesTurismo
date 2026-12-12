using SharedKernel.Testing;
using ReviewImageAccessibility = ViajantesTurismo.Management.Web.Components.Pages.Catalog.ReviewImageAccessibility;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Covers reviews and drafts that meet another version of the photo.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class ReviewImageAccessibilityConcurrencyTests : BunitContext
{
    private const string Approve = "button.btn-primary";
    private const string Generate = "button.btn-outline-primary";
    private const string Changed = "The description of this photo was changed after you opened it. Nothing was saved, and your text is still here.";

    private readonly CatalogMediaImageDto image = new()
    {
        Id = Guid.CreateVersion7(),
        AltText = "Cyclists crossing a mountain pass.",
        ResponsiveVariants = [],
        RequiresHumanReview = true
    };

    private readonly FakeCatalogToursApiClient api = new();

    /// <summary>Registers the fake catalog API with one pending photo.</summary>
    public ReviewImageAccessibilityConcurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICatalogToursApiClient>(api);
        Services.AddRouting();
        api.Images = [image];
    }

    [Theory]
    [InlineData(Approve)]
    [InlineData(Generate)]
    public async Task A_description_that_someone_else_changed_is_shown_and_not_overwritten(string button)
    {
        // Arrange
        api.Draft = image with
        {
            AltText = "Generated text",
            IsAiGenerated = true
        };
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("#altText").ChangeAsync("My description");
        api.StoreImage(image with
        {
            AltText = "Their description",
            Caption = "Their caption",
            RequiresHumanReview = false
        });

        // Act
        await cut.Find(button).ClickAsync();

        // Assert
        var alert = cut.FindAll("[role='alert']").ShouldHaveSingleItem();
        alert.TextContent.ShouldContain(Changed, StringComparison.Ordinal);
        alert.TextContent.ShouldContain("The current description is approved", StringComparison.Ordinal);
        alert.TextContent.ShouldContain("Their caption", StringComparison.Ordinal);
        cut.Find("#currentAltText").TextContent.ShouldBe("Their description");
        cut.Find("#altText").GetAttribute("value").ShouldBe("My description");
        api.Images.ShouldHaveSingleItem().AltText.ShouldBe("Their description");
        api.SentImageEntityTags.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_approval_replaces_the_description_that_the_page_showed()
    {
        // Arrange
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("#altText").ChangeAsync("My description");
        api.StoreImage(image with
        {
            AltText = "Their description",
            RequiresHumanReview = false
        });
        await cut.Find(Approve).ClickAsync();

        // Act
        await cut.Find(Approve).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Markup.ShouldContain("Accessibility text approved for publication.", StringComparison.Ordinal);
        api.Images.ShouldHaveSingleItem().AltText.ShouldBe("My description");
        api.SentImageEntityTags.ShouldBe(["\"2\""]);
    }

    [Fact]
    public async Task The_reviewer_can_take_the_current_description_over()
    {
        // Arrange
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("#altText").ChangeAsync("My description");
        api.StoreImage(image with
        {
            AltText = string.Empty,
            IsDecorative = true
        });
        await cut.Find(Approve).ClickAsync();
        var decorative = cut.Find("[role='alert']").TextContent;

        // Act
        await cut.Find("button.btn-outline-danger").ClickAsync();

        // Assert
        decorative.ShouldContain("The current description is not approved yet", StringComparison.Ordinal);
        decorative.ShouldContain("this image is decorative.", StringComparison.Ordinal);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("#isDecorative").HasAttribute("checked").ShouldBeTrue();
        cut.Find("#altText").GetAttribute("value").ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData(Approve)]
    [InlineData(Generate)]
    public async Task A_change_of_another_language_does_not_stop_the_reviewer(string button)
    {
        // Arrange
        api.Draft = image with
        {
            AltText = "Generated text",
            IsAiGenerated = true
        };
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        api.StoreImage(image with
        {
            AccessibilityTexts = [new PublicMediaAccessibilityTextDto { Language = PublicContentLanguageTags.PortugueseBrazil, AltText = "Ciclistas" }]
        });

        // Act
        await cut.Find(button).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        api.SentImageEntityTags.ShouldBe(["\"2\""]);
    }

    [Fact]
    public async Task An_approval_sent_again_after_a_lost_reply_is_reported_as_saved()
    {
        // Arrange
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("#altText").ChangeAsync("My description");
        api.LoseNextReviewReply = true;
        await cut.Find(Approve).ClickAsync();
        var afterLostReply = cut.Find("[role='alert']").TextContent;

        // Act
        await cut.Find(Approve).ClickAsync();

        // Assert
        afterLostReply.ShouldBe("Accessibility text could not be saved. Try again later.");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Markup.ShouldContain("Accessibility text approved for publication.", StringComparison.Ordinal);
        api.SentImageEntityTags.ShouldBe(["\"1\"", "\"1\""]);
    }

    [Fact]
    public async Task An_approval_after_a_draft_names_the_version_of_the_draft()
    {
        // Arrange
        api.Draft = image with
        {
            AltText = "Generated text",
            IsAiGenerated = true
        };
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find(Generate).ClickAsync();
        await cut.Find(Approve).ClickAsync();

        // Assert
        api.SentImageEntityTags.ShouldBe(["\"1\"", "\"2\""]);
        api.GetMediaImageCallCount.ShouldBe(1);
        api.Images.ShouldHaveSingleItem().RequiresHumanReview.ShouldBeFalse();
    }

    [Fact]
    public async Task A_draft_for_a_photo_that_is_gone_says_so()
    {
        // Arrange
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        api.Images = [];

        // Act
        await cut.Find(Generate).ClickAsync();

        // Assert
        cut.FindAll("[role='alert']").ShouldHaveSingleItem().TextContent.ShouldBe("Image was not found.");
    }
}
