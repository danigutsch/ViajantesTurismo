using Microsoft.Extensions.Hosting;
using SharedKernel.Testing;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Api.Operations;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class DispositionHistoryVerificationKeyEntryTests
{
    [Fact]
    public void An_empty_verification_key_entry_is_malformed_configuration()
    {
        // Arrange
        var options = new DispositionHistorySigningOptions
        {
            KeyId = "prod-2026-12",
            Key = Convert.ToBase64String(Enumerable.Repeat((byte)7, 32).ToArray()),
        };
        options.VerificationKeys.Add(null!);
        var validator = new DispositionHistorySigningOptionsValidator(new TestHostEnvironment("ViajantesTurismo.Admin.Api.Tests")
        {
            EnvironmentName = Environments.Production,
        });

        // Act
        var result = validator.Validate(null, options);
        var built = options.TryBuildKeyRing(out var keyRing);

        // Assert
        result.FailureMessage.ShouldBe(DispositionHistorySigningOptionsValidator.InvalidKeyMessage);
        built.ShouldBeFalse();
        keyRing.ShouldBeNull();
    }
}
