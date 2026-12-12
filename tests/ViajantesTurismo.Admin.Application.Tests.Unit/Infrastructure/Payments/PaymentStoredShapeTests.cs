using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Payments;

/// <summary>Pins the JSON inside protected payment columns, which stored rows must keep matching.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentStoredShapeTests
{
    /// <summary>Each protected snapshot with its JSON metadata and its stored form.</summary>
    public static TheoryData<string, object, string> Snapshots => new()
    {
        { nameof(PaymentStoredShapeData.History), PaymentStoredShapeData.History, PaymentStoredShapeData.HistoryJson },
        { nameof(PaymentStoredShapeData.Account), PaymentStoredShapeData.Account, PaymentStoredShapeData.AccountJson },
        { nameof(PaymentStoredShapeData.Instruction), PaymentStoredShapeData.Instruction, PaymentStoredShapeData.InstructionJson }
    };

    [Theory]
    [MemberData(nameof(Snapshots), DisableDiscoveryEnumeration = true)]
    public void A_payment_snapshot_is_written_and_read_in_its_stored_shape(string snapshot, object state, string json)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(state);
        var metadata = PaymentPersistenceJsonContext.Default.GetTypeInfo(state.GetType()).ShouldNotBeNull();
        var stored = JsonNode.Parse(json).ShouldNotBeNull().ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        // Act
        var written = JsonSerializer.Serialize(state, metadata);
        var read = JsonSerializer.Deserialize(stored, metadata);
        var rewritten = JsonSerializer.Serialize(read, metadata);

        // Assert
        written.ShouldBe(stored, snapshot);
        rewritten.ShouldBe(stored, snapshot);
    }

    [Fact]
    public void A_stored_history_without_one_of_its_collections_is_rejected()
    {
        // Arrange
        var stored = JsonNode.Parse(PaymentStoredShapeData.HistoryJson).ShouldNotBeNull().AsObject();
        stored.Remove(nameof(BookingFinancialState.Quotes)).ShouldBeTrue();

        // Act
        var state = JsonSerializer.Deserialize(stored.ToJsonString(), PaymentPersistenceJsonContext.Default.BookingFinancialState);
        var restored = BookingFinancialHistory.Restore(state);

        // Assert
        restored.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_stored_history_with_a_null_collection_is_rejected()
    {
        // Arrange
        var stored = JsonNode.Parse(PaymentStoredShapeData.HistoryJson).ShouldNotBeNull();
        stored[nameof(BookingFinancialState.Quotes)] = null;

        // Act
        var read = () => JsonSerializer.Deserialize(stored.ToJsonString(), PaymentPersistenceJsonContext.Default.BookingFinancialState);

        // Assert
        read.ShouldThrow<JsonException>();
    }
}
