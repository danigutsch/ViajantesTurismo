using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class ConflictResolutionSerializationTests
{
    [Fact]
    public void No_resolutions_serialize_to_an_empty_value()
    {
        // Arrange
        var resolutions = new Dictionary<string, string>();

        // Act
        var serialized = ConflictResolutionSerialization.Serialize(resolutions);

        // Assert
        serialized.ShouldBeEmpty();
    }

    [Fact]
    public void Resolutions_round_trip_with_separator_characters_escaped()
    {
        // Arrange
        var resolutions = new Dictionary<string, string>
        {
            ["alice+tour=1;x@example.test"] = "overwrite",
            ["bob@example.test"] = "keep",
        };

        // Act
        var serialized = ConflictResolutionSerialization.Serialize(resolutions);
        var parsed = ConflictResolutionSerialization.Parse(serialized);

        // Assert
        serialized.ShouldBe("alice%2Btour%3D1%3Bx%40example.test=overwrite;bob%40example.test=keep");
        parsed.Count.ShouldBe(2);
        parsed["alice+tour=1;x@example.test"].ShouldBe("overwrite");
        parsed["bob@example.test"].ShouldBe("keep");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_or_blank_value_parses_to_no_resolutions(string? serialized)
    {
        // Arrange
        IEqualityComparer<string> expectedComparer = StringComparer.OrdinalIgnoreCase;

        // Act
        var parsed = ConflictResolutionSerialization.Parse(serialized);

        // Assert
        parsed.ShouldBeEmpty();
        parsed.Comparer.ShouldBe(expectedComparer);
    }

    [Fact]
    public void Parsing_matches_emails_without_regard_to_case_and_keeps_the_last_decision()
    {
        // Arrange
        const string serialized = "Alice%40Example.test=keep;alice%40example.test=overwrite";

        // Act
        var parsed = ConflictResolutionSerialization.Parse(serialized);

        // Assert
        parsed.ShouldHaveSingleItem();
        parsed["ALICE@EXAMPLE.TEST"].ShouldBe("overwrite");
    }

    [Theory]
    [InlineData("no-separator")]
    [InlineData("=keep")]
    [InlineData("alice%40example.test=")]
    [InlineData("%20=keep")]
    [InlineData("alice%40example.test=%20")]
    public void Pairs_without_both_an_email_and_a_decision_are_skipped(string malformedPair)
    {
        // Arrange
        var serialized = $"{malformedPair};;bob%40example.test=keep";

        // Act
        var parsed = ConflictResolutionSerialization.Parse(serialized);

        // Assert
        parsed.ShouldHaveSingleItem();
        parsed["bob@example.test"].ShouldBe("keep");
    }

    [Fact]
    public void Serializing_requires_a_dictionary()
    {
        // Arrange
        Action serialize = () => ConflictResolutionSerialization.Serialize(null!);

        // Act
        var exception = serialize.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("conflictResolutions");
    }
}
