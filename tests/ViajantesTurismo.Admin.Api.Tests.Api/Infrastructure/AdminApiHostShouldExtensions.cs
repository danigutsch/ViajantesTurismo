using SharedKernel.DispositionHold;
using SharedKernel.MalwareScanning;
using SharedKernel.Mediator;
using SharedKernel.Mediator.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Names what a test expects of the services a composed Admin API host resolves.</summary>
internal static class AdminApiHostShouldExtensions
{
    /// <summary>Asserts that the services required by the mapped mutation endpoints resolve.</summary>
    public static void ShouldResolveMappedMutationDependencies(this WebApplicationFactory<ApiMarker> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        using var scope = factory.Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<IQueryService>();
        _ = scope.ServiceProvider.GetRequiredService<CustomerImportWorkflowService>();
        _ = scope.ServiceProvider.GetRequiredService<IMalwareScanner>();
        _ = scope.ServiceProvider.GetRequiredService<ISender>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<ConfirmBookingCommand, Result>>();
    }

    /// <summary>Asserts that the services required by the mapped document endpoints resolve.</summary>
    public static void ShouldResolveMappedDocumentDependencies(this WebApplicationFactory<ApiMarker> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        using var scope = factory.Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<IDocumentQueryService>();
        _ = scope.ServiceProvider.GetRequiredService<DocumentAuditWriter>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<GenerateContractDraftCommand, Result<Guid>>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<GenerateContractDraftCommand, Result<Guid>>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<BeginDocumentReviewCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<BeginDocumentReviewCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<RequestDocumentChangesCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<RequestDocumentChangesCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<AcknowledgeDocumentChangesCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<AcknowledgeDocumentChangesCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<UpdateDocumentFieldCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<UpdateDocumentFieldCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<ApproveDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<ApproveDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<FinalizeDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<FinalizeDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<GetFinalizedDocumentArtifactHandler>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<RegenerateDocumentDraftCommand, Result<Guid>>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<RegenerateDocumentDraftCommand, Result<Guid>>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<VoidDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<VoidDocumentCommand, Result>>();
        _ = scope.ServiceProvider.GetRequiredService<AdminTransactionBehavior<PlaceDocumentHoldCommand, Result<Hold>>>();
        _ = scope.ServiceProvider.GetRequiredService<IAfterRollback<PlaceDocumentHoldCommand, Result<Hold>>>();
    }
}
