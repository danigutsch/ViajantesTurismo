using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests;

[TestScope(TestScope.Unit)]
public sealed class OperationsInstantTests
{
    [Theory]
    [InlineData("2026-11-30T09:00Z", 0)]
    [InlineData("2026-11-30T09:00:00Z", 0)]
    [InlineData(" 2026-11-30T09:00:00.5Z ", 5_000_000)]
    [InlineData("2026-11-30T09:00:00.1234567Z", 1_234_567)]
    [InlineData("2026-11-30T09:00+00:00", 0)]
    [InlineData("2026-11-30T09:00:00+00:00", 0)]
    [InlineData("2026-11-30T09:00:00.0000000+00:00", 0)]
    public void Reads_an_instant_that_states_UTC(string text, long expectedTicks)
    {
        // Arrange
        var expected = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero).AddTicks(expectedTicks);

        // Act
        var parsed = OperationsInstant.TryParse(text, out var instant);

        // Assert
        parsed.ShouldBeTrue();
        instant.ShouldBe(expected);
        instant.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-11-30")]
    [InlineData("2026-11-30T09:00:00")]
    [InlineData("2026-11-30 09:00:00Z")]
    [InlineData("2026-11-30T09:00:00+01:00")]
    [InlineData("2026-11-30T09:00:00-03:00")]
    [InlineData("2026-13-01T09:00:00Z")]
    [InlineData("30/11/2026 09:00")]
    public void Refuses_text_that_is_not_an_explicit_UTC_instant(string? text)
    {
        // Act
        var parsed = OperationsInstant.TryParse(text, out _);

        // Assert
        parsed.ShouldBeFalse();
    }

    [Fact]
    public void Shows_an_instant_in_UTC()
    {
        // Arrange
        var instant = new DateTimeOffset(2026, 11, 30, 6, 0, 0, TimeSpan.FromHours(-3));

        // Act
        var shown = OperationsInstant.Display(instant);

        // Assert
        shown.ShouldBe("2026-11-30 09:00:00Z");
    }
}
