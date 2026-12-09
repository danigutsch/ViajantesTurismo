using System.Globalization;

namespace ViajantesTurismo.Architecture.Analyzers.Tests.Unit;

public sealed class ProductionApiHttpAnalyzerResolutionTests
{
    private const string CatalogBase = "new Uri(\"https+http://catalog-api\")";
    private const string CatalogRequest = "var request = new HttpRequestMessage(HttpMethod.Get, \"https+http://catalog-api/v1\"); ";

    [Fact]
    public void Initialize_requires_a_context()
    {
        // Arrange
        var analyzer = new ProductionApiHttpAnalyzer();

        // Act
        var exception = ShouldAssertionExtensions.ShouldThrow<ArgumentNullException>(() => analyzer.Initialize(null!));

        // Assert
        exception.ParamName.ShouldBe("context");
    }

    [Theory]
    [InlineData("client.BaseAddress = true ? " + CatalogBase + " : runtimeUri;")]
    [InlineData("client.BaseAddress = " + CatalogBase + " + new RelativeEndpoint();")]
    [InlineData("var host = \"catalog-api\"; var attempts = 0; attempts++; client.BaseAddress = new Uri($\"https+http://{host}\");")]
    [InlineData("var host = \"catalog-api\"; _ = int.TryParse(configured, out var port); client.BaseAddress = new Uri($\"https+http://{host}\");")]
    [InlineData("client.BaseAddress = new Uri(new Uri(\"https://provider.example\"), \"https+http://catalog-api/v1\");")]
    [InlineData("string? value; if (flag) { value = configured; } else { value = null; } client.BaseAddress = new Uri(value ?? \"https+http://catalog-api\");")]
    [InlineData("services.AddHttpClient(\"provider\", configure => { configure.Timeout = TimeSpan.FromSeconds(5); configure.BaseAddress = " + CatalogBase + "; });")]
    public async Task Statically_known_base_addresses_remain_destinations(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData("client.BaseAddress = false ? " + CatalogBase + " : runtimeUri;")]
    [InlineData("client.BaseAddress = flag ? new Uri(\"https+http://api\") : runtimeUri;")]
    [InlineData("var host = \"catalog-api\"; System.Threading.Volatile.Write(ref host, configured); client.BaseAddress = new Uri($\"https+http://{host}\");")]
    [InlineData("client.BaseAddress = new Uri($\"https+http://{ResourceNames.CatalogApi,11}\");")]
    [InlineData("var settings = new EndpointSettings(); settings.BaseAddress = " + CatalogBase + ";")]
    public async Task Unreachable_own_or_runtime_base_addresses_are_not_destinations(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("var suffix = \"-api\"; services.AddHttpClient(\"catalog\" + suffix);")]
    [InlineData("var suffix = \"api\"; _ = factory.CreateClient($\"catalog-{suffix}\");")]
    [InlineData("services.AddHttpClient(\"catalog-\" + (string)(object)\"api\");")]
    public async Task Composed_named_clients_resolve_static_components_to_an_exact_resource_name(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData("services.AddHttpClient(configured + \"-api\");")]
    [InlineData("services.AddHttpClient(\"catalog-\" + configured);")]
    [InlineData("services.AddHttpClient(\"catalog-api\" + string.Empty);")]
    [InlineData("services.AddHttpClient(string.Empty);")]
    [InlineData("services.AddHttpClient(ResourceNames.IdentityProvider);")]
    [InlineData("var shard = 1; services.AddHttpClient($\"catalog-api{shard + 1}\");")]
    [InlineData("var name = \"catalog\"; name = name + \"-api\"; services.AddHttpClient(name);")]
    [InlineData("string name; if (flag) { name = \"provider\"; } else { name = \"catalog-api\"; } _ = factory.CreateClient($\"{name}\");")]
    public async Task Named_clients_with_runtime_or_unrelated_components_are_not_guessed(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("(string)(object)\"v1\"")]
    [InlineData("new Uri(\"v1\", UriKind.RelativeOrAbsolute)")]
    public async Task Two_argument_URI_statically_relative_components_keep_the_internal_base_destination(string relativeComponent)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeComponent);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(
            $"client.BaseAddress = new Uri({CatalogBase}, {relativeComponent});");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData("new RoutePath()")]
    [InlineData("(object)configured as string")]
    [InlineData("\"http://[\"")]
    [InlineData("new Uri(new Uri(\"https://provider.example\"), \"v1\")")]
    [InlineData("new Uri(\"https://provider.example/v1\")")]
    [InlineData("new Uri(\"https://provider.example/v1\", UriKind.Absolute)")]
    [InlineData("new Uri(\"v1\", UriKind.Absolute)")]
    [InlineData("new Uri(\"v1\", kind)")]
    [InlineData("new Uri(\"v1\", new UriCreationOptions())")]
    public async Task Two_argument_URI_components_that_are_not_statically_relative_are_not_guessed(string relativeComponent)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeComponent);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(
            $"client.BaseAddress = new Uri({CatalogBase}, {relativeComponent});");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("string path; if (flag) { path = \"v1\"; } else { path = \"v2\"; } client.BaseAddress = new Uri(" + CatalogBase + ", path);")]
    [InlineData("var relative = new Uri(\"v1\", UriKind.Relative); relative = new Uri(" + CatalogBase + ", relative); client.BaseAddress = relative;")]
    public async Task Two_argument_URI_ambiguous_or_self_referential_local_components_remain_unresolved(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("var first = otherRequest; var second = first; first = second; first.RequestUri = runtimeUri;")]
    [InlineData("HttpRequestMessage alias; if (flag) { alias = request; } else { alias = otherRequest; } alias.RequestUri = runtimeUri;")]
    public async Task Request_URI_mutation_through_a_local_that_is_not_a_definite_alias_preserves_the_destination(string mutation)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(mutation);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(
            $"{CatalogRequest}{mutation} _ = client.SendAsync(request);");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Fact]
    public async Task Runtime_request_URI_mutation_through_a_converted_request_reference_invalidates_the_original_destination()
    {
        // Arrange
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(
            $"{CatalogRequest}((HttpRequestMessage)(object)request).RequestUri = runtimeUri; _ = client.SendAsync(request);");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("object boxed = request; ((HttpRequestMessage)boxed).RequestUri = runtimeUri;")]
    [InlineData("var alias = request; object boxed = alias; ((HttpRequestMessage)boxed).RequestUri = runtimeUri;")]
    [InlineData("var alias = request; alias.RequestUri = runtimeUri;")]
    public async Task Runtime_request_URI_mutation_through_a_definite_alias_invalidates_the_original_destination(string mutation)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(mutation);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(
            $"{CatalogRequest}{mutation} _ = client.SendAsync(request);");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("new HttpRequestMessage { Method = HttpMethod.Post, RequestUri = new Uri(\"https+http://catalog-api/v1\") }")]
    [InlineData("new HttpRequestMessage(HttpMethod.Get, \"https+http://catalog-api/v1\") { Version = new Version(2, 0) }")]
    public async Task Request_initializers_that_set_other_properties_keep_the_known_destination(string request)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(request);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource($"_ = client.SendAsync({request});");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData("_ = client.GetFromJsonAsync<object>(\"https+http://catalog-api/v1\");")]
    [InlineData("_ = client.GetFromJsonAsAsyncEnumerable<object>(\"https+http://catalog-api/v1\");")]
    [InlineData("_ = client.PostAsJsonAsync(\"https+http://catalog-api/v1\", configured);")]
    [InlineData("_ = client.PutAsJsonAsync(\"https+http://catalog-api/v1\", configured);")]
    [InlineData("_ = client.PatchAsJsonAsync(\"https+http://catalog-api/v1\", configured);")]
    public async Task JSON_request_extensions_resolve_known_HTTP_destinations(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData("services.AddHttpClient(\"api\");")]
    [InlineData("var destination = flag ? ResourceNames.CatalogApi : ResourceNames.Api; client.BaseAddress = new Uri($\"https+http://{destination}\");")]
    public async Task Catalog_to_admin_calls_report_the_catalog_source_and_the_admin_destination(string statements)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(statements);
        var source = ProductionApiHttpAnalyzerTestData.ConfigureSource(statements);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source, AnalyzerTestHarness.CatalogApiAssemblyName);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        message.ShouldContain("Production API project 'Catalog API'", StringComparison.Ordinal);
        message.ShouldContain("Admin API ('api')", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AnalyzerTestHarness.CatalogApiAssemblyName, "ViajantesTurismo.Admin.Contracts.Http")]
    [InlineData(AnalyzerTestHarness.CatalogApiAssemblyName, "ViajantesTurismo.Admin.Contracts.Http.Tours")]
    [InlineData(AnalyzerTestHarness.AdminApiAssemblyName, "ViajantesTurismo.Catalog.Contracts.Http")]
    [InlineData(AnalyzerTestHarness.AdminApiAssemblyName, "ViajantesTurismo.Catalog.Contracts.Http.Tours")]
    [InlineData(AnalyzerTestHarness.AdminApiAssemblyName, "ViajantesTurismo.Branding.Contracts.Http.Management")]
    public async Task Typed_clients_from_another_API_contract_namespace_are_destinations(string assemblyName, string contractNamespace)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contractNamespace);
        var source = ProductionApiHttpAnalyzerTestData.TypedClientSource(contractNamespace);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source, assemblyName);

        // Assert
        diagnostics.ShouldHaveSingleItem(static candidate => candidate.Id == ArchitectureDiagnosticIds.ProductionApiHttp);
    }

    [Theory]
    [InlineData(AnalyzerTestHarness.AdminApiAssemblyName, "ViajantesTurismo.Admin.Contracts.Http")]
    [InlineData(AnalyzerTestHarness.CatalogApiAssemblyName, "ViajantesTurismo.Catalog.Contracts.Http")]
    [InlineData(AnalyzerTestHarness.AdminApiAssemblyName, "ViajantesTurismo.Catalog.Contracts.HttpClients")]
    public async Task Typed_clients_from_the_own_or_an_unrelated_contract_namespace_are_not_destinations(string assemblyName, string contractNamespace)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contractNamespace);
        var source = ProductionApiHttpAnalyzerTestData.TypedClientSource(contractNamespace);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(source, assemblyName);

        // Assert
        diagnostics.ShouldBeEmpty();
    }
}
