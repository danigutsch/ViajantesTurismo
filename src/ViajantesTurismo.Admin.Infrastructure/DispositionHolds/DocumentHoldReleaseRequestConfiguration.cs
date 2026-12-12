using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

/// <summary>Maps hold release requests; a hold has at most one request, because a withdrawn one is removed and an approved one releases it.</summary>
internal sealed class DocumentHoldReleaseRequestConfiguration : IEntityTypeConfiguration<DocumentHoldReleaseRequest>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DocumentHoldReleaseRequest> entity)
    {
        entity.ToTable(DispositionHoldSchema.ReleaseRequestsTable, DispositionHoldSchema.Name);
        entity.HasKey(request => request.Id).HasUniqueRule(AdminUniqueRules.CallerSentId);
        entity.Property(request => request.Id).ValueGeneratedNever();
        entity.Property(request => request.Version).IsConcurrencyToken();
        entity.Property(request => request.ProposedBy).HasMaxLength(DocumentHoldReleaseRequest.MaxActorIdLength).IsRequired();
        entity.Property(request => request.ReasonCode).HasMaxLength(DocumentHoldReleaseRequest.MaxReasonCodeLength).IsRequired();
        entity.Property(request => request.ApprovedBy).HasMaxLength(DocumentHoldReleaseRequest.MaxActorIdLength);
        entity.Ignore(request => request.IsPending);
        entity.HasIndex(request => request.HoldId).IsUnique().HasUniqueRule(AdminUniqueRules.LostRace);
        entity.HasIndex(request => request.DocumentLineageId);
    }
}
