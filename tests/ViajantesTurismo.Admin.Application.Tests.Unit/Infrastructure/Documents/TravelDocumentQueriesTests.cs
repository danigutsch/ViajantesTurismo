using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Protects reading a travel document whose lineage and facts are read one after the other.</summary>
public sealed class TravelDocumentQueriesTests
{
    [Fact]
    public async Task A_document_that_a_purge_removed_after_its_lineage_was_read_is_not_found()
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var lineageReadBeforeThePurge = Result.Ok(new PersistedDocumentLineage(TravelDocumentBuilder.Create().Lineage, 1));

        // Act
        var document = await scope.DbContext.TravelDocuments.Attach(lineageReadBeforeThePurge, TestContext.Current.CancellationToken);

        // Assert
        document.ShouldBeNull();
    }
}
