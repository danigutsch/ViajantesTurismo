using ViajantesTurismo.AppHost.Tests.Architecture.Repository;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class OtlpExportBoundaryTests
{
    [Fact]
    public void Production_hosts_export_telemetry_only_through_the_collector_routed_service_defaults()
    {
        // Arrange
        var sourceRoot = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src");

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(sourceRoot).ToArray();

        // Assert
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Theory]
    [InlineData("services.AddOpenTelemetry().UseOtlpExporter();", "UseOtlpExporter")]
    [InlineData("tracing.AddOtlpExporter(options => options.Endpoint = new Uri(\"http://tempo:4317\"));", "AddOtlpExporter")]
    [InlineData("var options = new OtlpExporterOptions();", "OtlpExporterOptions")]
    [InlineData("using OpenTelemetry.Exporter;", "OpenTelemetry.Exporter")]
    public void A_code_configured_exporter_is_reported(string statement, string expectedToken)
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile("ViajantesTurismo.Admin.Api/Telemetry.cs", statement);

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        var violation = violations.ShouldHaveSingleItem();
        violation.ShouldStartWith("ViajantesTurismo.Admin.Api/Telemetry.cs:1 ", StringComparison.Ordinal);
        violation.ShouldContain(expectedToken, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exporter_package_reference_is_reported()
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile(
            "ViajantesTurismo.Catalog.Api/ViajantesTurismo.Catalog.Api.csproj",
            "<Project>\n  <ItemGroup>\n    <PackageReference Include=\"OpenTelemetry.Exporter.OpenTelemetryProtocol\" />\n  </ItemGroup>\n</Project>");

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        violations.ShouldHaveSingleItem().ShouldStartWith("ViajantesTurismo.Catalog.Api/ViajantesTurismo.Catalog.Api.csproj:3 ", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ViajantesTurismo.Admin.Api/appsettings.json", "{ \"OTEL_EXPORTER_OTLP_TRACES_ENDPOINT\": \"http://tempo:4318\" }")]
    [InlineData("ViajantesTurismo.Public.Web/Properties/launchSettings.json", "{ \"OTEL_EXPORTER_OTLP_LOGS_ENDPOINT\": \"http://loki:4318\" }")]
    [InlineData("ViajantesTurismo.AppHost/ObservabilityStackResourceExtensions.cs", ".WithEnvironment(\"OTEL_EXPORTER_OTLP_METRICS_ENDPOINT\", backend)")]
    public void A_signal_specific_endpoint_is_reported_even_in_the_collector_routing(string relativePath, string content)
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile(relativePath, content);

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        violations.ShouldHaveSingleItem().ShouldContain("signal-specific OTLP endpoint", StringComparison.Ordinal);
    }

    [Fact]
    public void The_generic_endpoint_is_allowed_only_in_the_collector_routing()
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        const string assignment = ".WithEnvironment(\"OTEL_EXPORTER_OTLP_ENDPOINT\", collector)";
        workspace.WriteFile("ViajantesTurismo.AppHost/ObservabilityStackResourceExtensions.cs", assignment);
        workspace.WriteFile("ViajantesTurismo.AppHost/AppHostComposition.cs", assignment);
        workspace.WriteFile("ViajantesTurismo.Admin.Api/appsettings.Production.json", "{ \"OTEL_EXPORTER_OTLP_ENDPOINT\": \"http://tempo:4317\" }");

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        violations.Length.ShouldBe(2);
        violations.ShouldContain(violation => violation.StartsWith("ViajantesTurismo.AppHost/AppHostComposition.cs:1 ", StringComparison.Ordinal));
        violations.ShouldContain(violation => violation.StartsWith("ViajantesTurismo.Admin.Api/appsettings.Production.json:1 ", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_output_is_not_scanned()
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile("ViajantesTurismo.Admin.Api/obj/Release/Generated.cs", "tracing.AddOtlpExporter();");
        workspace.WriteFile("ViajantesTurismo.Admin.Api/bin/Release/appsettings.json", "{ \"OTEL_EXPORTER_OTLP_ENDPOINT\": \"http://tempo:4317\" }");

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void The_locked_transitive_exporter_of_the_service_defaults_is_not_reported()
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile("ViajantesTurismo.Admin.Api/packages.lock.json", "{ \"OpenTelemetry.Exporter.OpenTelemetryProtocol\": { \"type\": \"Transitive\" } }");

        // Act
        var violations = OtlpExportBoundaryPolicy.FindViolations(workspace.RootPath).ToArray();

        // Assert
        violations.ShouldBeEmpty();
    }
}
