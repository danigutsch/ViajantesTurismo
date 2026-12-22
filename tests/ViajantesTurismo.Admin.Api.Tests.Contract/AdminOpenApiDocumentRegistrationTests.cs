using Microsoft.OpenApi;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>
/// Verifies that Admin named OpenAPI documents expose the intended boundary slices.
/// </summary>
public sealed class AdminOpenApiDocumentRegistrationTests
{
    [Fact]
    public async Task Generates_a_tours_document_containing_only_tours_paths()
    {
        // Arrange
        string[] endpointGroups = ["MapToursEndpoints", "MapCustomerEndpoints", "MapBookingEndpoints"];

        // Act
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            "tours", TestContext.Current.CancellationToken, endpointGroups);

        // Assert
        document.ShouldHavePaths("/api/v1/tours", "/api/v1/tours/{id}");
        document.ShouldNotHavePaths("/tours", "/api/v1/customers", "/api/v1/bookings");
    }

    [Theory]
    [InlineData("tours")]
    [InlineData("v1")]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public async Task Tour_retirement_describes_the_accepted_response_location(string documentName)
    {
        // Arrange
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            documentName,
            TestContext.Current.CancellationToken,
            "MapToursEndpoints");

        // Act
        var delete = document.Paths["/api/v1/tours/{id}"].Operations.ShouldNotBeNull()[HttpMethod.Delete];
        var accepted = delete.Responses.ShouldNotBeNull()["202"];

        // Assert
        var location = accepted.Headers.ShouldNotBeNull()["Location"];
        location.Required.ShouldBeTrue();
        var schema = location.Schema.ShouldNotBeNull();
        schema.Type.ShouldBe(JsonSchemaType.String);
        schema.Format.ShouldBe("uri-reference");
        document.Paths["/api/v1/tours/{id}/retirement"].Operations.ShouldNotBeNull().Keys.ShouldContain(HttpMethod.Get);
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public async Task Generates_a_customers_document_including_import_paths()
    {
        // Arrange
        const string commitImportPath = "/api/v1/customers/import/commit";
        string[] endpointGroups = ["MapCustomerEndpoints", "MapToursEndpoints"];

        // Act
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            "customers", TestContext.Current.CancellationToken, endpointGroups);
        var importSchema = AdminOpenApiDocumentRegistrationTestHelpers.GetMultipartSchema(document, commitImportPath);
        var commitImport = AdminOpenApiDocumentRegistrationTestHelpers.GetPostOperation(document, commitImportPath);
        var commitImportRequestBody = commitImport.RequestBody.ShouldNotBeNull();
        var commitImportContent = commitImportRequestBody.Content.ShouldNotBeNull();
        var commitImportPathParameters = AdminOpenApiDocumentRegistrationTestHelpers.GetParametersIn(commitImport, ParameterLocation.Path);
        var commitImportQueryParameters = AdminOpenApiDocumentRegistrationTestHelpers.GetParametersIn(commitImport, ParameterLocation.Query);

        // Assert
        document.ShouldHavePaths(
            "/api/v1/customers", "/api/v1/customers/{id}", "/api/v1/customers/import", commitImportPath);
        document.ShouldNotHavePaths("/customers", "/api/v1/tours");

        importSchema.AllOf.ShouldBeNull();
        var properties = importSchema.Properties.ShouldNotBeNull();
        properties.ContainsKey("file").ShouldBeTrue();
        properties.ContainsKey("conflictResolutions").ShouldBeTrue();
        commitImportRequestBody.Required.ShouldBeTrue();
        commitImportContent.Count.ShouldBe(1);
        commitImportContent.Keys.ShouldHaveSingleItem().ShouldBe("multipart/form-data");
        commitImportPathParameters.ShouldBeEmpty();
        commitImportQueryParameters.ShouldBeEmpty();
    }

    [Fact]
    public async Task Generates_a_documents_document_containing_only_document_paths()
    {
        // Arrange
        string[] endpointGroups = ["MapDocumentEndpoints", "MapBookingEndpoints", "MapCustomerEndpoints"];

        // Act
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            "documents", TestContext.Current.CancellationToken, endpointGroups);

        // Assert
        document.ShouldHavePaths(
            "/api/v1/documents/{id}",
            "/api/v1/documents/{id}/download",
            "/api/v1/documents/bookings/{bookingId}/contract-drafts");
        document.ShouldNotHavePaths("/api/v1/bookings", "/api/v1/customers");
    }

    [Theory]
    [InlineData("documents")]
    [InlineData("v1")]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public async Task Document_draft_commands_describe_the_idempotency_header_as_required(string documentName)
    {
        // Arrange
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            documentName,
            TestContext.Current.CancellationToken,
            "MapDocumentEndpoints");
        string[] commandPaths =
        [
            "/api/v1/documents/bookings/{bookingId}/contract-drafts",
            "/api/v1/documents/{id}/regenerate"
        ];

        // Act
        var commandOperations = commandPaths
            .Select(path => document.Paths[path].Operations.ShouldNotBeNull()[HttpMethod.Post])
            .ToArray();

        // Assert
        foreach (var operation in commandOperations)
        {
            var parameter = operation.Parameters.ShouldNotBeNull().ShouldHaveSingleItem(
                parameter => parameter.Name == "Idempotency-Key" && parameter.In == ParameterLocation.Header);
            parameter.Required.ShouldBeTrue();
        }
    }

    [Fact]
    public void Documents_document_describes_validation_problems_for_generate_regenerate_and_update()
    {
        // Arrange
        var snapshot = CanonicalOpenApiSnapshot.Of("documents");
        (string Path, string Method)[] validationOperations =
        [
            ("/api/v1/documents/bookings/{bookingId}/contract-drafts", "post"),
            ("/api/v1/documents/{id}/regenerate", "post"),
            ("/api/v1/documents/{id}/fields/{fieldId}", "patch")
        ];

        // Act
        var validationResponses = validationOperations
            .Select(operation => snapshot.Operation(operation.Path, operation.Method)["responses"].ShouldNotBeNull().AsObject()["400"].ShouldNotBeNull().AsObject())
            .ToArray();
        var validationProblem = snapshot.Schema("HttpValidationProblemDetails");

        // Assert
        foreach (var response in validationResponses)
        {
            var problem = response["content"].ShouldNotBeNull().AsObject()["application/problem+json"].ShouldNotBeNull().AsObject();
            problem["schema"].ShouldNotBeNull().ShouldReferenceSchema("HttpValidationProblemDetails");
        }

        var properties = validationProblem["properties"].ShouldNotBeNull().AsObject();
        properties.ContainsKey("errors").ShouldBeTrue();
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Documents_document_describes_required_route_identity_and_idempotency_headers()
    {
        // Arrange
        var snapshot = CanonicalOpenApiSnapshot.Of("documents");
        (string Path, string RouteParameterName)[] idempotentOperations =
        [
            ("/api/v1/documents/bookings/{bookingId}/contract-drafts", "bookingId"),
            ("/api/v1/documents/{id}/regenerate", "id")
        ];

        // Act
        var declared = idempotentOperations.Select(operation =>
        {
            var parameters = CanonicalOpenApiSnapshot.ParametersOf(snapshot.Operation(operation.Path, "post"));
            return (
                Header: parameters.ShouldHaveSingleItem(parameter => parameter["name"]?.GetValue<string>() == "Idempotency-Key"),
                Route: parameters.ShouldHaveSingleItem(parameter => parameter["name"]?.GetValue<string>() == operation.RouteParameterName));
        }).ToArray();

        // Assert
        foreach (var (header, route) in declared)
        {
            route.ShouldBeRequiredIn("path");
            header.ShouldBeRequiredIn("header");
            header["schema"].ShouldNotBeNull().AsObject()["type"].ShouldNotBeNull().GetValue<string>().ShouldBe("string");
        }
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Customer_create_operation_uses_required_JSON_body_and_no_URL_parameters()
    {
        // Arrange
        var snapshot = CanonicalOpenApiSnapshot.Of("customers");

        // Act
        var create = snapshot.Operation("/api/v1/customers", "post");
        var parameters = CanonicalOpenApiSnapshot.ParametersOfOrNone(create);

        // Assert
        create["operationId"].ShouldNotBeNull().GetValue<string>().ShouldBe("CreateCustomer");
        create.ShouldHaveRequiredJsonBody("CreateCustomerDto");
        CanonicalOpenApiSnapshot.In(parameters, "path").ShouldBeEmpty();
        CanonicalOpenApiSnapshot.In(parameters, "query").ShouldBeEmpty();
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Customer_update_operation_uses_required_JSON_body_and_only_required_ID_path_parameter()
    {
        // Arrange
        var snapshot = CanonicalOpenApiSnapshot.Of("customers");

        // Act
        var update = snapshot.Operation("/api/v1/customers/{id}", "put");
        var parameters = CanonicalOpenApiSnapshot.ParametersOf(update);
        var routeParameter = CanonicalOpenApiSnapshot.In(parameters, "path").ShouldHaveSingleItem();

        // Assert
        update["operationId"].ShouldNotBeNull().GetValue<string>().ShouldBe("UpdateCustomer");
        update.ShouldHaveRequiredJsonBody("UpdateCustomerDto");
        routeParameter["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("id");
        routeParameter.ShouldBeRequiredIn("path");
        CanonicalOpenApiSnapshot.In(parameters, "query").ShouldBeEmpty();
    }

    [Fact]
    public void Documents_document_describes_HTML_download_as_binary()
    {
        // Arrange
        var snapshot = CanonicalOpenApiSnapshot.Of("documents");

        // Act
        var success = snapshot.Operation("/api/v1/documents/{id}/download", "get")["responses"].ShouldNotBeNull().AsObject()["200"].ShouldNotBeNull().AsObject();
        var schema = success["content"].ShouldNotBeNull().AsObject()["text/html"].ShouldNotBeNull().AsObject()["schema"].ShouldNotBeNull().AsObject();
        var stream = snapshot.Schema("Stream");

        // Assert
        schema.ShouldReferenceSchema("Stream");
        stream["type"].ShouldNotBeNull().GetValue<string>().ShouldBe("string");
        stream["format"].ShouldNotBeNull().GetValue<string>().ShouldBe("binary");
    }

    [Fact]
    public async Task Generates_a_v1_document_including_error_documentation_paths()
    {
        // Arrange
        string[] endpointGroups = ["MapToursEndpoints", "MapCustomerEndpoints", "MapBookingEndpoints", "MapErrorDocumentationEndpoints"];

        // Act
        var document = await AdminOpenApiDocumentFactory.CreateDocument(
            "v1", TestContext.Current.CancellationToken, endpointGroups);

        // Assert
        document.Info.Version.ShouldBe("1.0");
        document.ShouldHavePaths(
            "/api/v1/tours",
            "/api/v1/customers",
            "/api/v1/bookings",
            "/api/v1/docs/errors",
            "/api/v1/docs/errors/{identifier}");
        document.ShouldNotHavePaths("/docs/errors");
    }
}
