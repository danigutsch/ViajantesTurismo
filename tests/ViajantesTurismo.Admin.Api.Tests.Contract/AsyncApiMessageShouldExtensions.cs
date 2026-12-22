using System.Text.Json;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Expectations on the messages and schemas of the checked-in AsyncAPI document.</summary>
internal static class AsyncApiMessageShouldExtensions
{
    /// <summary>Expects message headers that pin the event type and version and require both.</summary>
    /// <param name="headers">The headers of the message.</param>
    /// <param name="eventType">The pinned event type.</param>
    /// <param name="eventVersion">The pinned event version.</param>
    public static void ShouldPinTheEvent(this JsonElement headers, string eventType, int eventVersion)
    {
        headers.GetProperty("properties").GetProperty("eventType").GetProperty("const").GetString().ShouldBe(eventType);
        headers.GetProperty("properties").GetProperty("eventVersion").GetProperty("const").GetInt32().ShouldBe(eventVersion);
        headers.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ShouldContain("eventType");
        headers.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ShouldContain("eventVersion");
    }

    /// <summary>Expects message metadata that names the Catalog context and its consumer as the only consumer.</summary>
    /// <param name="metadata">The <c>x-viajantes</c> metadata of the message.</param>
    public static void ShouldBeConsumedOnlyByCatalog(this JsonElement metadata)
    {
        var contexts = metadata.GetProperty("consumerContexts").EnumerateArray().Select(item => item.GetString()).ToArray();
        var names = metadata.GetProperty("consumerNames").EnumerateArray().Select(item => item.GetString()).ToArray();

        contexts.Length.ShouldBe(1);
        contexts.ShouldContain("Catalog");
        names.Length.ShouldBe(1);
        names.ShouldContain(IntegrationEventConsumerNames.Catalog);
    }

    /// <summary>Expects a payload schema that declares every named property.</summary>
    /// <param name="schema">The payload schema.</param>
    /// <param name="properties">The property names.</param>
    public static void ShouldDeclare(this JsonElement schema, params string[] properties)
    {
        foreach (var property in properties)
        {
            schema.GetProperty("properties").TryGetProperty(property, out _).ShouldBeTrue();
        }
    }
}
