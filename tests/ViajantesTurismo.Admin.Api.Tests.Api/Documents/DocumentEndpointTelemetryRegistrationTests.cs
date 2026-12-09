using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers document operation measurement on a host that registered no document telemetry.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentEndpointTelemetryRegistrationTests
{
    [Fact]
    public async Task A_host_without_document_telemetry_maps_its_document_routes_unmeasured()
    {
        // Arrange
        await using var app = WebApplication.CreateSlimBuilder().Build();
        var group = app.MapGroup("/documents");

        // Act
        var observed = group.ObserveDocumentOperations();
        observed.MapGet("/probe", () => "ok");

        // Assert
        observed.ShouldBeSameAs(group);
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ShouldHaveSingleItem();
        endpoint.DisplayName.ShouldNotBeNull().ShouldContain("/documents/probe", StringComparison.Ordinal);
    }
}
