using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SharedKernel.Testing;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>
/// Proves the document authority decision: every document route is Admin-only, so the Operator and Reader roles are
/// forbidden before any audit, write, or log of request content, and one principal holding only Admin passes every
/// route's policy.
/// </summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentRouteAuthorityTests
{
    private const string RequestMarker = "SYNTHETIC_TRAVELER_EMAIL_4E19@example.invalid";

    [Theory]
    [InlineData("Operator")]
    [InlineData("Reader")]
    public async Task Non_admin_staff_roles_are_forbidden_on_every_document_route_without_audit_or_content_logs(string role)
    {
        // Arrange
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        using var loggerProvider = new RecordingLoggerProvider();
        await using var api = DocumentApiScenario.Create(services =>
        {
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
        }, role);

        // Act
        var outcomes = await DocumentRouteSweep.Send(api.Client, DocumentRouteSweep.WithOperationKeyAndMarkedBody(RequestMarker), TestContext.Current.CancellationToken);

        // Assert
        outcomes.ShouldAllBeRefusedWithoutDisclosure(HttpStatusCode.Forbidden, RequestMarker);
        auditStore.Records.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        DocumentPrivacyLogText.From(loggerProvider).ShouldNotContain(RequestMarker, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sole_admin_principal_passes_the_policy_of_every_document_route()
    {
        // Arrange
        var missingDocuments = new MissingDocumentServices();
        await using var api = DocumentApiScenario.Create(services =>
        {
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<Application.Documents.IDocumentQueryService>();
            services.AddSingleton<Application.Documents.IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(new CapturingDocumentAuditStore());
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            services.RemoveAll<IDocumentHoldQuery>();
            services.AddSingleton<IDocumentHoldQuery>(new FakeDocumentHoldQuery(new InMemoryDispositionHoldStore()));
        });

        // Act
        var outcomes = await DocumentRouteSweep.Send(api.Client, DocumentRouteSweep.WithInvalidOperationKey(), TestContext.Current.CancellationToken);

        // Assert
        outcomes.Where(outcome => outcome.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            .Select(outcome => $"{outcome.Method} {outcome.Pattern}: {outcome.StatusCode}")
            .ShouldBeEmpty();
    }
}
