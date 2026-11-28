using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Maps the private, append-only audit for messaging controls.</summary>
internal sealed class MessagingControlAuditConfiguration : IEntityTypeConfiguration<MessagingControlAudit>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<MessagingControlAudit> entity)
    {
        entity.ToTable(OperationsAuditSchema.MessagingControlTable, OperationsAuditSchema.Name);
        entity.HasKey(audit => audit.RequestId);
        entity.Property(audit => audit.RequestId).ValueGeneratedNever();
        entity.Property(audit => audit.Action).HasConversion<string>().HasMaxLength(64).IsRequired();
        entity.Property(audit => audit.EventId).HasMaxLength(ContractConstants.MaxMessagingEventIdLength).IsRequired();
        entity.Property(audit => audit.ActorId).HasMaxLength(DocumentAuditLimits.MaxActorIdLength).IsRequired();
        entity.Property(audit => audit.Reason).HasMaxLength(ContractConstants.MaxMessagingControlReasonLength).IsRequired();
        entity.Property(audit => audit.OccurredAtUtc).IsRequired();
        entity.HasIndex(audit => new { audit.EventId, audit.OccurredAtUtc });
    }
}
