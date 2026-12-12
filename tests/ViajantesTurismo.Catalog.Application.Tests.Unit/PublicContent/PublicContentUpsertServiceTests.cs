using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.PublicContent;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class PublicContentUpsertServiceTests
{
    [Fact]
    public async Task Upsert_saves_canonical_content_that_requires_review()
    {
        // Arrange
        var store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = "Welcome",
            Body = "Ride with us"
        });
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.PortugueseBrazil,
            Title = "Bem-vindo",
            Body = "Pedale conosco",
            RequiresHumanReview = true
        });

        // Act
        var result = await service.Upsert(" home.hero ", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var saved = await store.GetContent("HOME.HERO", TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(request.Id);
        result.Value.Key.ShouldBe("HOME.HERO");
        result.Value.PublicationState.ShouldBe(PublicContentPublicationState.ReviewRequired);
        saved.ShouldNotBeNull();
        saved.Key.ShouldBe("HOME.HERO");
        saved.PublicationState.ShouldBe(PublicContentPublicationState.ReviewRequired);
    }

    [Fact]
    public async Task Upsert_refuses_an_empty_identifier_and_saves_nothing()
    {
        // Arrange
        var store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.Empty,
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants =
            [
                new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" },
                new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" }
            ]
        };

        // Act
        var result = await service.Upsert("home.hero", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var saved = await store.ListOverviewPage(null, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["id"]);
        saved.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_updates_only_the_expected_version_of_the_entry_with_its_identifier()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var service = new PublicContentUpsertService(new TestPublicContentStore());
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants =
            [
                new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" },
                new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" }
            ]
        };
        var other = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants =
            [
                new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" },
                new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" }
            ]
        };

        // Act
        var created = await service.Upsert("home.hero", request, isExpectedVersion: null, ct);
        var unseen = await service.Upsert("home.hero", request, isExpectedVersion: null, ct);
        var updated = await service.Upsert("home.hero", request, version => version == 1, ct);
        var stale = await service.Upsert("home.hero", request, version => version == 1, ct);
        var refused = await service.Upsert("home.hero", other, version => version == 2, ct);
        var notStored = await service.Upsert("home.footer", request, version => version == 2, ct);

        // Assert
        created.IsSuccess.ShouldBeTrue();
        unseen.ErrorDetails.ShouldBe(PublicContentErrors.VersionRequired().ErrorDetails);
        updated.IsSuccess.ShouldBeTrue();
        updated.Value.Id.ShouldBe(request.Id);
        updated.Value.Version.ShouldBe(2);
        stale.ErrorDetails.ShouldBe(PublicContentErrors.ChangedSinceRead().ErrorDetails);
        notStored.ErrorDetails.ShouldBe(PublicContentErrors.ChangedSinceRead().ErrorDetails);
        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.ErrorDetails.ShouldBe(PublicContentErrors.KeyAlreadyUsed().ErrorDetails);
    }

    [Fact]
    public async Task Upsert_refuses_a_request_without_variants_and_saves_nothing()
    {
        // Arrange
        var store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants = null!
        };

        // Act
        var result = await service.Upsert("home.hero", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var saved = await store.ListOverviewPage(null, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors[nameof(UpsertPublicContentRequest.Variants)].ShouldHaveSingleItem().ShouldBe("Variants are required.");
        saved.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_refuses_a_missing_variant_entry_and_saves_nothing()
    {
        // Arrange
        var store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = "Welcome",
            Body = "Ride with us"
        });
        request.Variants.Add(null!);

        // Act
        var result = await service.Upsert("home.hero", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var saved = await store.ListOverviewPage(null, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors[nameof(UpsertPublicContentRequest.Variants)].ShouldHaveSingleItem().ShouldBe("Variants cannot contain null entries.");
        saved.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_reports_the_fields_of_an_invalid_variant_and_saves_nothing()
    {
        // Arrange
        var store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = " ",
            Body = "Ride with us"
        });

        // Act
        var result = await service.Upsert("home.hero", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var saved = await store.ListOverviewPage(null, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PublicContentVariant.Title));
        saved.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Saved_content_is_read_back_by_its_validated_key()
    {
        // Arrange
        IPublicContentStore store = new TestPublicContentStore();
        var service = new PublicContentUpsertService(store);
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = "Welcome",
            Body = "Ride with us"
        });
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.PortugueseBrazil,
            Title = "Bem-vindo",
            Body = "Pedale conosco"
        });
        var upserted = await service.Upsert("home.hero", request, isExpectedVersion: null, TestContext.Current.CancellationToken);
        var key = PublicContentKey.Create("home.hero").Value;
        var otherKey = PublicContentKey.Create("home.footer").Value;

        // Act
        var found = await store.GetContent(key, TestContext.Current.CancellationToken);
        var missing = await store.GetContent(otherKey, TestContext.Current.CancellationToken);

        // Assert
        upserted.IsSuccess.ShouldBeTrue();
        found.ShouldNotBeNull().ContentKey.ShouldBe(key);
        missing.ShouldBeNull();
    }
}
