using SharedKernel.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Documents;

/// <summary>
/// Verifies that the canonical Admin OpenAPI artifacts publish the regeneration requirement of the document read model.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
[Trait(TestTraitNames.SurfaceName, TestTraitValues.OpenApiSurface)]
public sealed class DocumentsOpenApiCanonicalArtifactTests
{
    [Theory]
    [InlineData("documents.openapi.json")]
    [InlineData("v1.openapi.json")]
    public async Task The_document_read_model_declares_the_regeneration_requirement_as_an_optional_boolean(string artifact)
    {
        // Act
        var (type, required) = await DocumentsOpenApiDocumentSchema.ReadDocumentProperty(
            artifact, "requiresRegeneration", TestContext.Current.CancellationToken);

        // Assert
        type.ShouldBe("boolean");
        required.ShouldBeFalse();
    }
}
