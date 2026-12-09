using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Api.Tests.Api.Payments;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers a payment instruction download the payment workflow refuses: the caller sees the refusal and it is audited.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class PaymentInstructionDownloadRefusalTests
{
    [Theory]
    [InlineData(ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData(ResultStatus.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    public async Task A_refused_payment_instruction_download_keeps_its_own_status_and_is_audited_as_rejected(
        ResultStatus refusal,
        HttpStatusCode expectedStatus)
    {
        // Arrange
        var store = LifecycleDocumentStore.PaymentInstructions();
        var snapshot = RetainedPaymentInstruction.Snapshot(store.Document.Id);
        var readModel = RetainedPaymentInstruction.Document(store.Document.Id, snapshot.Terms.BookingId);
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<ISender>();
            services.AddSingleton<ISender>(new FixedOutcomeSender(refusal));
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(readModel));
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(store);
            services.RemoveAll<IPaymentInstructionStore>();
            services.AddSingleton<IPaymentInstructionStore>(new RetainedPaymentInstructionStore(snapshot));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/documents/{readModel.Id}/download", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(DocumentAuditOperation.Download);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ArtifactUnavailable);
        audit.DocumentId.ShouldBe(readModel.Id);
    }
}
