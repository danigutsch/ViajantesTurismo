using System.Security.Cryptography;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentProtectionStartupTests
{
    private const string KeyDirectorySetting = "Payments:Protection:KeyDirectory";
    private const string CertificatePathSetting = "Payments:Protection:CertificatePath";
    private const string PreviousCertificatePathSetting = "Payments:Protection:PreviousCertificates:0:Path";

    [Theory]
    [InlineData(KeyDirectorySetting, "")]
    [InlineData(KeyDirectorySetting, "relative-payment-keys")]
    [InlineData(KeyDirectorySetting, "/vt-payment-keys-that-do-not-exist/keys")]
    [InlineData(CertificatePathSetting, "")]
    [InlineData(CertificatePathSetting, "relative-first.pfx")]
    [InlineData(PreviousCertificatePathSetting, "")]
    [InlineData(PreviousCertificatePathSetting, "relative-previous.pfx")]
    public void Enabled_payments_fail_startup_without_a_usable_key_directory_and_certificates(string setting, string value)
    {
        // Arrange
        using var scenario = new PaymentKeyRingScenario();

        // Act
        var open = () => scenario.OpenWith(setting, value);

        // Assert
        open.ShouldThrow<InvalidOperationException>();
        scenario.ReadKeyDocuments().ShouldBeEmpty();
    }

    [Fact]
    public void A_certificate_without_its_private_key_fails_startup()
    {
        // Arrange
        using var scenario = new PaymentKeyRingScenario();
        var publicOnly = scenario.WriteCertificateWithoutPrivateKey();

        // Act
        var open = () => scenario.OpenWith(CertificatePathSetting, publicOnly);

        // Assert
        open.ShouldThrow<CryptographicException>();
        scenario.ReadKeyDocuments().ShouldBeEmpty();
    }

    [Fact]
    public void Disabled_payments_without_a_key_directory_start_with_every_protector_unavailable()
    {
        // Arrange
        using var scenario = new PaymentKeyRingScenario();
        using var protection = scenario.OpenWith(KeyDirectorySetting, null, enabled: false);

        // Act
        var accounts = () => protection.Accounts;
        var ledgers = () => protection.Ledgers;
        var snapshots = () => protection.InstructionSnapshots;
        var artifacts = () => protection.InstructionArtifacts;

        // Assert
        protection.Enabled.ShouldBeFalse();
        accounts.ShouldThrow<InvalidOperationException>();
        ledgers.ShouldThrow<InvalidOperationException>();
        snapshots.ShouldThrow<InvalidOperationException>();
        artifacts.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void Disabled_payments_with_a_key_directory_keep_historical_data_readable()
    {
        // Arrange
        using var scenario = new PaymentKeyRingScenario();
        byte[] ciphertext;
        using (var enabled = scenario.Open())
        {
            ciphertext = enabled.Ledgers.Protect("booking", [4, 5, 6]);
        }

        // Act
        using var disabled = scenario.OpenWith("Payments:Enabled", "false");
        var restored = disabled.Ledgers.Unprotect("booking", ciphertext);

        // Assert
        disabled.Enabled.ShouldBeFalse();
        restored.ShouldBe([4, 5, 6]);
    }

    [Fact]
    public void Disposing_protection_disposes_the_provider_it_wraps()
    {
        // Arrange
        using var provider = new DisposableDataProtectionProvider();
        var protection = new PaymentProtection(provider);
        var ciphertext = protection.InstructionArtifacts.Protect("document", [7]);

        // Act
        protection.Dispose();

        // Assert
        protection.Enabled.ShouldBeTrue();
        ciphertext.ShouldNotBe([7]);
        provider.Disposed.ShouldBeTrue();
    }
}
