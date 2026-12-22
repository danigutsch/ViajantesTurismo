using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Customers;

/// <summary>
/// Expectations on the customers OpenAPI contract slice.
/// </summary>
internal static class CustomersOpenApiAssertions
{
    /// <summary>
    /// Expects the canonical customers contract slice values that consumers rely on.
    /// </summary>
    public static void ShouldMatchCanonicalConsumerSlice(this CustomersOpenApiContractDto contract)
    {
        contract.OpenApiVersion.ShouldBe("3.2.0");
        contract.Title.ShouldBe("ViajantesTurismo.Admin.Api | customers");
        contract.GetCustomerPageOperationId.ShouldBe("GetCustomerPage");
        contract.SearchCustomerOptionsOperationId.ShouldBe("SearchCustomerOptions");
        contract.CustomerOptionSearchSchemaReference.ShouldBe("#/components/schemas/CustomerOptionSearchDto");
        contract.GetCustomerByIdOperationId.ShouldBe("GetCustomerById");
        contract.CreateCustomerOperationId.ShouldBe("CreateCustomer");
        contract.CreateCustomerSchemaReference.ShouldBe("#/components/schemas/CreateCustomerDto");
        contract.UpdateCustomerOperationId.ShouldBe("UpdateCustomer");
        contract.UpdateCustomerSchemaReference.ShouldBe("#/components/schemas/UpdateCustomerDto");
        contract.ImportCustomersOperationId.ShouldBe("ImportCustomers");
        contract.ImportCustomersSchemaReference.ShouldBe("#/components/schemas/IFormFile");
        contract.CommitImportOperationId.ShouldBe("CommitImportWithResolutions");
        contract.CommitImportSchemaToken.ShouldBe("multipart-object-properties:file+conflictResolutions");
    }

    /// <summary>
    /// Expects the generated customers contract slice to stay compatible with the canonical one.
    /// </summary>
    public static void ShouldMatchCanonicalArtifact(
        this CustomersOpenApiContractDto generatedContract,
        CustomersOpenApiContractDto canonicalContract)
    {
        ContractArtifactAssertions.MatchesGeneratedArtifact(canonicalContract, generatedContract);
    }

    /// <summary>
    /// Expects a document without the superseded customers operation: no GET on the collection.
    /// </summary>
    public static void ShouldNotDefineSupersededOperations(this CustomersOpenApiDocumentDto document)
    {
        var collection = document.Paths.ShouldNotBeNull().GetValueOrDefault(CustomersOpenApiDocumentClient.RoutePrefix).ShouldNotBeNull();

        collection.Get.ShouldBeNull();
    }
}
