using Microsoft.Extensions.Configuration;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Payments;

public sealed class PaymentOptionsTests
{
    [Fact]
    public void Payments_are_disabled_without_configuration()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();

        // Act
        var options = PaymentOptions.Read(configuration);

        // Assert
        options.Enabled.ShouldBeFalse();
        options.BusinessTimeZone.ShouldBeNull();
    }

    [Fact]
    public void The_payments_section_enables_the_workflows_in_its_business_time_zone()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Payments:Enabled"] = "true",
                ["Payments:BusinessTimeZone"] = "Europe/Lisbon"
            })
            .Build();

        // Act
        var options = PaymentOptions.Read(configuration);

        // Assert
        options.Enabled.ShouldBeTrue();
        options.BusinessTimeZone.ShouldBe("Europe/Lisbon");
    }

    [Fact]
    public void A_switch_that_is_not_a_boolean_is_rejected()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Enabled"] = "yes" })
            .Build();

        // Act
        Action action = () => PaymentOptions.Read(configuration);

        // Assert
        action.ShouldThrow<InvalidOperationException>();
    }
}
