using System.Text.Json.Nodes;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Expectations on the JSON of an OpenAPI snapshot.</summary>
internal static class OpenApiJsonShouldExtensions
{
    /// <summary>Expects a schema node that references the named component schema.</summary>
    /// <param name="schema">The schema node.</param>
    /// <param name="schemaName">The name of the component schema.</param>
    public static void ShouldReferenceSchema(this JsonNode schema, string schemaName) =>
        schema["$ref"].ShouldNotBeNull().GetValue<string>().ShouldBe($"#/components/schemas/{schemaName}");

    /// <summary>Expects a schema node that is an array of the named component schema.</summary>
    /// <param name="schema">The schema node.</param>
    /// <param name="schemaName">The name of the item schema.</param>
    public static void ShouldBeArrayOf(this JsonNode schema, string schemaName)
    {
        schema["type"].ShouldNotBeNull().GetValue<string>().ShouldBe("array");
        schema["items"].ShouldNotBeNull().ShouldReferenceSchema(schemaName);
    }

    /// <summary>Expects a resource schema whose optional <c>links</c> array holds hypermedia links, so typed consumers can receive it.</summary>
    /// <param name="schema">The resource schema.</param>
    public static void ShouldDeclareOptionalLinks(this JsonNode schema)
    {
        schema["required"].ShouldNotBeNull().AsArray().Select(field => field.ShouldNotBeNull().GetValue<string>())
            .ShouldNotContain("links");
        var links = schema["properties"].ShouldNotBeNull()["links"].ShouldNotBeNull();
        links["type"].ShouldNotBeNull().AsArray()
            .Select(type => type.ShouldNotBeNull().GetValue<string>()).ShouldContain("array");
        links["items"].ShouldNotBeNull().ShouldReferenceSchema("HypermediaLink");
    }

    /// <summary>Expects a parameter that is declared in the location and required.</summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="location">The location, for example <c>path</c> or <c>header</c>.</param>
    public static void ShouldBeRequiredIn(this JsonObject parameter, string location)
    {
        parameter["in"].ShouldNotBeNull().GetValue<string>().ShouldBe(location);
        parameter["required"].ShouldNotBeNull().GetValue<bool>().ShouldBeTrue();
    }

    /// <summary>Expects an operation whose request body is required JSON of the named component schema.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="schemaName">The name of the request schema.</param>
    public static void ShouldHaveRequiredJsonBody(this JsonObject operation, string schemaName)
    {
        var requestBody = operation["requestBody"].ShouldNotBeNull().AsObject();
        requestBody["required"].ShouldNotBeNull().GetValue<bool>().ShouldBeTrue();
        requestBody["content"].ShouldNotBeNull().AsObject()["application/json"]
            .ShouldNotBeNull().AsObject()["schema"].ShouldNotBeNull().AsObject().ShouldReferenceSchema(schemaName);
    }
}
