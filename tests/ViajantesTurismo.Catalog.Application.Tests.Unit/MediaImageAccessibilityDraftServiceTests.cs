using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using SharedKernel.AI;
using SharedKernel.Testing.AI;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.AiAccessibilityCapability)]
[Collection(CatalogTelemetryGroup.Name)]
public sealed class MediaImageAccessibilityDraftServiceTests
{
    [Theory]
    [InlineData(false, null, null, null)]
    [InlineData(true, 12L, 7L, "0.0045")]
    [InlineData(true, 0L, null, null)]
    [InlineData(true, null, null, "0")]
    [InlineData(true, -1L, -2L, "-1")]
    public async Task Provider_usage_is_counted_with_only_bounded_token_dimensions(bool hasUsage, long? inputTokens, long? outputTokens, string? reportedCost)
    {
        // Arrange
        decimal? cost = reportedCost is null ? null : decimal.Parse(reportedCost, CultureInfo.InvariantCulture);
        var generation = new ImageTextGenerationResult("Private generated text", null)
        {
            Usage = hasUsage ? new ImageTextGenerationUsage(inputTokens, outputTokens, cost) : null
        };
        var scenario = AccessibilityDraftScenario.SourceStored(new TestImageTextGenerator(generation));
        var service = scenario.CreateService();
        using var usage = new GenerationUsageRecorder();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates, Context = "Private prompt" },
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        usage.ShouldHaveCounted(inputTokens, outputTokens, cost);
    }

    [Fact]
    public async Task Generated_draft_records_a_persistable_pending_timestamp()
    {
        // Arrange
        var scenario = AccessibilityDraftScenario.SourceStored(new TestImageTextGenerator(new ImageTextGenerationResult("A beach", null)));
        var generatedAt = new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        var service = scenario.ServiceWithClock(new FakeTimeProvider(generatedAt));

        // Act
        var result = await service.GenerateDraft(scenario.Edit, new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.PortugueseBrazil }, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = scenario.ImageStore.Current.AccessibilityTexts.ShouldHaveSingleItem(text => text.Language == PublicContentCultures.PortugueseBrazil);
        draft.PendingDraftCreatedAt.ShouldBe(generatedAt);
    }

    [Fact]
    public async Task Generation_attempt_emits_completion_telemetry_without_private_input()
    {
        // Arrange
        var scenario = AccessibilityDraftScenario.SourceStored(new TestImageTextGenerator(new ImageTextGenerationResult("A beach", null)));
        var provenance = new MediaImageAccessibilityGenerationProvenance("litellm", "configured-model", "artifact-version", "configuration-fingerprint");
        var service = scenario.ServiceWithProvenance(provenance);
        var activities = new ConcurrentQueue<Activity>();
        using var activityListener = CatalogTelemetryTestsHelpers.CreateActivityListener(activities);
        var measurements = new ConcurrentQueue<string>();
        using var listener = CatalogTelemetryTestsHelpers.CreateMeterListener(measurements);

        // Act
        var result = await service.GenerateDraft(scenario.Edit, new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates, Context = "Private context" }, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        measurements.Contains("catalog.media_accessibility.generation.attempts").ShouldBeTrue();
        measurements.Contains("catalog.media_accessibility.generation.completed").ShouldBeTrue();
        measurements.Contains("catalog.media_accessibility.generation.duration").ShouldBeTrue();
        scenario.ImageStore.Current.RequiresHumanReview.ShouldBeTrue();
        var generation = activities.ShouldHaveSingleItem(activity => activity.OperationName == "catalog.media_accessibility.generate");
        generation.GetTagItem("catalog.outcome").ShouldBe("success");
        generation.GetTagItem("gen_ai.request.model").ShouldBe("configured-model");
        generation.GetTagItem("gen_ai.response.model").ShouldBe("unreported");
        generation.GetTagItem("catalog.media_accessibility.prompt_version").ShouldBe("artifact-version");
        generation.GetTagItem("catalog.media_accessibility.config_version").ShouldBe("configuration-fingerprint");
        generation.TagObjects.Select(tag => tag.Key).ShouldNotContain("context");
        generation.TagObjects.Any(tag => Equals(tag.Value, "Private context")).ShouldBeFalse();
    }

    [Fact]
    public async Task Cancelled_generation_records_cancelled_outcome_and_preserves_review_safety()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null))
        {
            BeforeResult = _ => new ValueTask(cancellation.CancelAsync()),
        };
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();
        var activities = new ConcurrentQueue<Activity>();
        using var listener = CatalogTelemetryTestsHelpers.CreateActivityListener(activities);

        // Act
        Func<Task> action = () => service.GenerateDraft(scenario.Edit, new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates }, cancellation.Token).AsTask();
        await action.ShouldThrow<TaskCanceledException>();

        // Assert
        var generation = activities.ShouldHaveSingleItem(activity => activity.OperationName == "catalog.media_accessibility.generate");
        generation.GetTagItem("catalog.outcome").ShouldBe("cancelled");
        generator.LastRequest.ShouldNotBeNull();
        scenario.ImageStore.Current.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public async Task Generate_draft_returns_invalid_when_language_is_missing()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.NoSourceObject(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = null },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_stores_AI_text_that_requires_human_review()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft beach alt", "Draft beach caption"));
        var scenario = AccessibilityDraftScenario.SourceStoredForImageWithExistingAltText(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput
            {
                Language = PublicContentCultures.EnglishUnitedStates,
                Context = "Homepage hero",
                Latitude = -23.55m,
                Longitude = -46.63m
            },
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.ImageStore.Current.AltText.ShouldBe("Draft beach alt");
        scenario.ImageStore.Current.Caption.ShouldBe("Draft beach caption");
        scenario.ImageStore.Current.IsAiGenerated.ShouldBeTrue();
        scenario.ImageStore.Current.RequiresHumanReview.ShouldBeTrue();

        var draft = scenario.ImageStore.Current.AccessibilityTexts.ShouldHaveSingleItem();
        draft.AltText.ShouldBe("Draft beach alt");
        draft.Caption.ShouldBe("Draft beach caption");
        draft.IsAiGenerated.ShouldBeTrue();
        draft.RequiresHumanReview.ShouldBeTrue();

        var recordedRequest = generator.LastRequest.ShouldNotBeNull();
        recordedRequest.ContentType.ShouldBe("image/jpeg");
        recordedRequest.Language.ShouldBe("en-US");
        recordedRequest.Context.ShouldBe("Homepage hero");
        recordedRequest.Latitude.ShouldBe(-23.55m);
        recordedRequest.Longitude.ShouldBe(-46.63m);
    }

    [Fact]
    public async Task Generate_draft_returns_not_found_when_source_object_is_missing()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.NoSourceObject(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_unavailable_when_source_object_cannot_be_opened()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceReadFails(generator, new IOException("Source unreadable."));
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_not_found_when_source_file_is_missing()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceReadFails(generator, new FileNotFoundException("Source missing."));
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_not_found_when_the_store_does_not_know_the_source_object_key()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceReadFails(generator, new KeyNotFoundException("Source key unknown."));
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Media image source object was not found.");
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_not_found_when_source_directory_is_missing()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceReadFails(generator, new DirectoryNotFoundException("Source directory missing."));
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_unavailable_when_source_object_access_is_denied()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceReadFails(generator, new UnauthorizedAccessException("Source denied."));
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_invalid_when_location_is_partial()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.NoSourceObject(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates, Latitude = -23.55m },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task Generate_draft_returns_unavailable_when_generator_fails()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null)) { Exception = new ImageTextGenerationException("Proxy failed.") };
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        scenario.ImageStore.Current.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public async Task Generate_draft_returns_unavailable_when_generator_is_misconfigured()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null)) { Exception = new InvalidOperationException("Missing model.") };
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        scenario.ImageStore.Current.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public async Task Generate_draft_returns_invalid_when_generated_alt_text_is_empty()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult(string.Empty, null));
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.EnglishUnitedStates },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.ImageStore.Current.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public async Task Generate_draft_uses_pt_br_language_tag()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Rascunho", null));
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = PublicContentCultures.PortugueseBrazil },
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var recordedRequest = generator.LastRequest.ShouldNotBeNull();
        recordedRequest.Language.ShouldBe("pt-BR");
    }

    [Fact]
    public async Task Generate_draft_uses_undetermined_language_tag_for_unknown_language()
    {
        // Arrange
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Draft alt", null));
        var scenario = AccessibilityDraftScenario.SourceStored(generator);
        var service = scenario.CreateService();

        // Act
        var result = await service.GenerateDraft(
            scenario.Edit,
            new MediaImageAccessibilityDraftInput { Language = ContentCulture.Restore("fr-FR") },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        generator.LastRequest.ShouldBeNull();
    }
}
