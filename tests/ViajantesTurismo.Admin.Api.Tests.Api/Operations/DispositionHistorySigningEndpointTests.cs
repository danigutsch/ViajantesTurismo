using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.Testing.AspNetCore;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DispositionHistorySigningEndpointTests
{
    private const string VerificationKeyIdKey = "Documents:DispositionHistory:Signing:VerificationKeys:0:KeyId";
    private const string VerificationKeyKey = "Documents:DispositionHistory:Signing:VerificationKeys:0:Key";

    [Fact]
    public async Task A_replay_refuses_a_file_changed_without_the_key_even_when_its_hash_was_restated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var restore = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        var backupPoint = occurredAt.AddMinutes(-30);
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);
        var replacement = Guid.CreateVersion7();
        var forged = DispositionHistoryApiScenario.Forge(file, source.History.Entries[0].TargetId, replacement);
        var text = Encoding.UTF8.GetString(file);
        var tagStart = text.IndexOf(",\"authenticationTag\":\"", StringComparison.Ordinal);
        var untagged = Encoding.UTF8.GetBytes(text.Remove(tagStart, ",\"authenticationTag\":\"".Length + 64 + 1));
        var firstVersion = Encoding.UTF8.GetBytes(text.Replace("\"formatVersion\":2", "\"formatVersion\":1", StringComparison.Ordinal));

        // Act
        using var forgedReplay = await restore.Replay(backupPoint, forged, ct);
        var forgedBody = await forgedReplay.Content.ReadAsStringAsync(ct);
        using var untaggedReplay = await restore.Replay(backupPoint, untagged, ct);
        var untaggedBody = await untaggedReplay.Content.ReadAsStringAsync(ct);
        using var firstVersionReplay = await restore.Replay(backupPoint, firstVersion, ct);
        var firstVersionBody = await firstVersionReplay.Content.ReadAsStringAsync(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        exported.StatusCode.ShouldBe(HttpStatusCode.OK);
        Encoding.UTF8.GetString(untagged).ShouldNotContain("authenticationTag", StringComparison.Ordinal);
        forgedReplay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        forgedBody.ShouldContain("authenticationTag", StringComparison.Ordinal);
        forgedBody.ShouldNotContain(replacement.ToString(), StringComparison.Ordinal);
        untaggedReplay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        untaggedBody.ShouldContain("authenticationTag", StringComparison.Ordinal);
        firstVersionReplay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        firstVersionBody.ShouldContain("formatVersion", StringComparison.Ordinal);
        restore.Target.Calls.ShouldBe(0);
        restore.History.Entries.ShouldBeEmpty();
        restore.History.Watermarks.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_host_with_another_key_refuses_the_file_until_it_lists_the_earlier_key_for_verification()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var otherKey = DispositionHistoryApiScenario.Create(configure: configuration =>
        {
            configuration[AdminApiTestHost.DispositionHistorySigningKeyIdKey] = DispositionHistoryApiScenario.OtherKeyId;
            configuration[AdminApiTestHost.DispositionHistorySigningKeyKey] = DispositionHistoryApiScenario.OtherKey;
        });
        await using var sameIdOtherKey = DispositionHistoryApiScenario.Create(configure: configuration =>
            configuration[AdminApiTestHost.DispositionHistorySigningKeyKey] = DispositionHistoryApiScenario.OtherKey);
        await using var rotated = DispositionHistoryApiScenario.Create(configure: configuration =>
        {
            configuration[AdminApiTestHost.DispositionHistorySigningKeyIdKey] = DispositionHistoryApiScenario.OtherKeyId;
            configuration[AdminApiTestHost.DispositionHistorySigningKeyKey] = DispositionHistoryApiScenario.OtherKey;
            configuration[VerificationKeyIdKey] = "test-2026-11";
            configuration[VerificationKeyKey] = AdminApiTestHost.DispositionHistorySigningKey;
        });
        var occurredAt = source.SeedHistory();
        var backupPoint = occurredAt.AddMinutes(-30);
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);

        // Act
        using var unknownKey = await otherKey.Replay(backupPoint, file, ct);
        var unknownKeyBody = await unknownKey.Content.ReadAsStringAsync(ct);
        using var wrongKey = await sameIdOtherKey.Replay(backupPoint, file, ct);
        var wrongKeyBody = await wrongKey.Content.ReadAsStringAsync(ct);
        using var afterRotation = await rotated.Replay(backupPoint, file, ct);
        using var rotatedWatermark = await rotated.RecordWatermark(occurredAt.AddHours(1), ct);
        using var rotatedExport = await rotated.Export(null, ct);
        var rotatedText = await rotatedExport.Content.ReadAsStringAsync(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        unknownKey.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknownKeyBody.ShouldContain("keyId", StringComparison.Ordinal);
        wrongKey.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        wrongKeyBody.ShouldContain("authenticationTag", StringComparison.Ordinal);
        otherKey.Target.Calls.ShouldBe(0);
        sameIdOtherKey.Target.Calls.ShouldBe(0);
        afterRotation.StatusCode.ShouldBe(HttpStatusCode.OK);
        rotated.Target.Calls.ShouldBe(2);
        rotatedWatermark.StatusCode.ShouldBe(HttpStatusCode.OK);
        rotatedExport.StatusCode.ShouldBe(HttpStatusCode.OK);
        rotatedText.ShouldContain($"\"keyId\":\"{DispositionHistoryApiScenario.OtherKeyId}\"", StringComparison.Ordinal);
        rotatedText.ShouldNotContain(DispositionHistoryApiScenario.OtherKey, StringComparison.Ordinal);
        rotatedText.ShouldNotContain(AdminApiTestHost.DispositionHistorySigningKey, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production")]
    public async Task A_host_outside_development_does_not_start_without_a_signing_key(string environment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(environment: environment, configureConfiguration: configuration =>
        {
            _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyIdKey);
            _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyKey);
        });

        // Act
        var failure = factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("Documents:DispositionHistory:Signing", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_host_does_not_start_with_a_malformed_signing_key_and_the_failure_does_not_state_it()
    {
        // Arrange
        var shortKey = Convert.ToBase64String("short marker-0001"u8);
        await using var factory = AdminApiTestHost.Create(configureConfiguration: configuration =>
            configuration[AdminApiTestHost.DispositionHistorySigningKeyKey] = shortKey);

        // Act
        var failure = factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldNotContain(shortKey, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_development_host_without_a_signing_key_starts_and_refuses_the_export_and_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var unconfigured = DispositionHistoryApiScenario.Create(configure: configuration =>
        {
            _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyIdKey);
            _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyKey);
        });
        var occurredAt = source.SeedHistory();
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);
        _ = unconfigured.SeedHistory();

        // Act
        using var watermark = await unconfigured.RecordWatermark(occurredAt.AddHours(1), ct);
        using var export = await unconfigured.Export(null, ct);
        using var replay = await unconfigured.Replay(occurredAt.AddMinutes(-30), file, ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        AdminApiTestHost.GetEnvironmentName(unconfigured.Factory).ShouldBe(Environments.Development);
        watermark.StatusCode.ShouldBe(HttpStatusCode.OK);
        export.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        replay.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        unconfigured.Target.Calls.ShouldBe(0);
        unconfigured.History.Entries.Count.ShouldBe(2);
    }
}
