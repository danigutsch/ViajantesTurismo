using System.Text;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SharedKernel.Testing;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Documents;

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
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        var outcomes = new List<(string Method, string Pattern, HttpStatusCode StatusCode)>();

        // Act
        foreach (var (Method, Pattern, RequestPath) in DocumentEndpointRouteCase.All)
        {
            using var request = new HttpRequestMessage(new HttpMethod(Method), new Uri(RequestPath, UriKind.Relative));
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
            if (!string.Equals(Method, HttpMethod.Get.Method, StringComparison.Ordinal))
            {
                request.Content = new StringContent($$"""{"value":"{{RequestMarker}}"}""", Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            body.ShouldNotContain(RequestMarker, StringComparison.Ordinal);
            DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
            outcomes.Add((Method, Pattern, response.StatusCode));
        }

        // Assert
        outcomes.Count.ShouldBe(DocumentEndpointRouteCase.All.Count);
        outcomes.Where(outcome => outcome.StatusCode != HttpStatusCode.Forbidden)
            .Select(outcome => $"{outcome.Method} {outcome.Pattern}: {outcome.StatusCode}")
            .ShouldBeEmpty();
        auditStore.Records.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        DocumentPrivacyLogText.From(loggerProvider).ShouldNotContain(RequestMarker, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sole_admin_principal_passes_the_policy_of_every_document_route()
    {
        // Arrange
        var missingDocuments = new MissingDocumentServices();
        await using var factory = AdminApiTestHost.Create(services =>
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
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var denied = new List<string>();

        // Act
        foreach (var (Method, Pattern, RequestPath) in DocumentEndpointRouteCase.All)
        {
            using var request = new HttpRequestMessage(new HttpMethod(Method), new Uri(RequestPath, UriKind.Relative));
            request.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                denied.Add($"{Method} {Pattern}: {response.StatusCode}");
            }
        }

        // Assert
        denied.ShouldBeEmpty();
    }
}
