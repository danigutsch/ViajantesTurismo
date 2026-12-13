using Microsoft.Extensions.Hosting;
using SharedKernel.Testing;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Api.Operations;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class DispositionHistorySigningOptionsTests
{
    private static readonly string CurrentKey = Convert.ToBase64String(Enumerable.Repeat((byte)7, 32).ToArray());
    private static readonly string EarlierKey = Convert.ToBase64String(Enumerable.Repeat((byte)8, 48).ToArray());

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void A_host_outside_development_does_not_start_without_a_signing_key(string environmentName)
    {
        // Arrange
        var validator = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = environmentName,
        });

        // Act
        var result = validator.Validate(null, new DispositionHistorySigningOptions());

        // Assert
        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe(DispositionHistorySigningOptionsValidator.MissingKeyMessage);
    }

    [Fact]
    public void A_development_host_starts_without_a_signing_key_and_then_holds_no_key()
    {
        // Arrange
        var options = new DispositionHistorySigningOptions();
        var validator = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = Environments.Development,
        });

        // Act
        var result = validator.Validate(null, options);
        var built = options.TryBuildKeyRing(out var keyRing);

        // Assert
        result.Succeeded.ShouldBeTrue();
        built.ShouldBeTrue();
        keyRing.ShouldBeNull();
    }

    [Fact]
    public void A_signing_key_and_verification_keys_build_a_ring_that_signs_with_the_current_key()
    {
        // Arrange
        var options = new DispositionHistorySigningOptions
        {
            KeyId = "prod-2026-12",
            Key = CurrentKey,
        };
        options.VerificationKeys.Add(new DispositionHistoryVerificationKeyOptions
        {
            KeyId = "prod-2026-06",
            Key = EarlierKey,
        });
        var validator = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = Environments.Production,
        });

        // Act
        var result = validator.Validate(null, options);
        var built = options.TryBuildKeyRing(out var keyRing);

        // Assert
        result.Succeeded.ShouldBeTrue();
        built.ShouldBeTrue();
        var ring = keyRing.ShouldNotBeNull();
        ring.Current.KeyId.ShouldBe("prod-2026-12");
        ring.Find("prod-2026-06").ShouldNotBeNull();
        ring.Find("prod-2025-01").ShouldBeNull();
    }

    [Theory]
    [InlineData("prod-2026-12", null, null, null)]
    [InlineData(null, "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", null, null)]
    [InlineData("prod-2026-12", "not base64 marker-0001", null, null)]
    [InlineData("prod-2026-12", "c2hvcnQgbWFya2VyLTAwMDE=", null, null)]
    [InlineData("has space", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", null, null)]
    [InlineData(null, null, "prod-2026-06", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("prod-2026-12", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", "prod-2026-12", "AQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQE=")]
    [InlineData("prod-2026-12", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", "prod-2026-06", "c2hvcnQ=")]
    [InlineData("prod-2026-12", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", "prod-2026-06", null)]
    public void Malformed_key_configuration_fails_in_every_environment_without_stating_a_configured_value(
        string? keyId, string? key, string? verificationKeyId, string? verificationKey)
    {
        // Arrange
        var options = new DispositionHistorySigningOptions
        {
            KeyId = keyId,
            Key = key,
        };
        if (verificationKeyId is not null)
        {
            options.VerificationKeys.Add(new DispositionHistoryVerificationKeyOptions
            {
                KeyId = verificationKeyId,
                Key = verificationKey,
            });
        }

        var development = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = Environments.Development,
        });
        var production = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = Environments.Production,
        });

        // Act
        var inDevelopment = development.Validate(null, options);
        var inProduction = production.Validate(null, options);
        var built = options.TryBuildKeyRing(out var keyRing);

        // Assert
        inDevelopment.FailureMessage.ShouldBe(DispositionHistorySigningOptionsValidator.InvalidKeyMessage);
        inProduction.FailureMessage.ShouldBe(DispositionHistorySigningOptionsValidator.InvalidKeyMessage);
        built.ShouldBeFalse();
        keyRing.ShouldBeNull();
    }

    [Fact]
    public void The_options_never_state_key_material_in_their_text()
    {
        // Arrange
        var options = new DispositionHistorySigningOptions
        {
            KeyId = "prod-2026-12",
            Key = CurrentKey,
        };
        var verification = new DispositionHistoryVerificationKeyOptions
        {
            KeyId = "prod-2026-06",
            Key = EarlierKey,
        };

        // Act
        var text = options.ToString();
        var verificationText = verification.ToString();

        // Assert
        text.ShouldBe("DispositionHistorySigningOptions [redacted]");
        verificationText.ShouldBe("DispositionHistoryVerificationKeyOptions [redacted]");
    }
}
