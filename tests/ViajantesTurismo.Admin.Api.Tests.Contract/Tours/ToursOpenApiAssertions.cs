using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Tours;

/// <summary>
/// Expectations on the tours OpenAPI contract slice.
/// </summary>
internal static class ToursOpenApiAssertions
{
    /// <summary>
    /// Expects the canonical tours contract slice values that consumers rely on.
    /// </summary>
    public static void ShouldMatchCanonicalConsumerSlice(this ToursOpenApiContractDto contract)
    {
        contract.OpenApiVersion.ShouldBe("3.2.0");
        contract.Title.ShouldBe("ViajantesTurismo.Admin.Api | tours");
        contract.GetTourByIdOperationId.ShouldBe("GetTourById");
        contract.CreateTourSchemaReference.ShouldBe("#/components/schemas/CreateTourDto");
        contract.UpdateTourSchemaReference.ShouldBe("#/components/schemas/UpdateTourDto");
        contract.SearchTourOptionsOperationId.ShouldBe("SearchTourOptions");
        contract.SearchTourOptionsSchemaReference.ShouldBe("#/components/schemas/TourOptionSearchDto");
        contract.GetTourPageOperationId.ShouldBe("GetTourPage");
    }

    /// <summary>
    /// Expects the generated tours contract slice to stay compatible with the canonical one.
    /// </summary>
    public static void ShouldMatchCanonicalArtifact(
        this ToursOpenApiContractDto generatedContract,
        ToursOpenApiContractDto canonicalContract)
    {
        ContractArtifactAssertions.MatchesGeneratedArtifact(canonicalContract, generatedContract);
    }

    /// <summary>
    /// Expects a document without the superseded tours operation: no GET on the collection.
    /// </summary>
    public static void ShouldNotDefineSupersededOperations(this ToursOpenApiDocumentDto document)
    {
        var collection = document.Paths.ShouldNotBeNull().GetValueOrDefault(ToursOpenApiDocumentClient.RoutePrefix).ShouldNotBeNull();

        collection.Get.ShouldBeNull();
    }
}
