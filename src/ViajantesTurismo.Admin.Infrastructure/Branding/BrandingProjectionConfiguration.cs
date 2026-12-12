using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;

namespace ViajantesTurismo.Admin.Infrastructure.Branding;

/// <summary>EF Core mapping for <see cref="BrandingProjectionRecord" /> in the branding projection schema.</summary>
internal sealed class BrandingProjectionConfiguration : IEntityTypeConfiguration<BrandingProjectionRecord>
{
    private const int MaxNameLength = 120;
    private const int MaxColorLength = 7;
    private const int MaxLogoUriLength = 2048;
    private const int Sha256HexLength = 64;
    private const int MaxContentTypeLength = 64;
    private const string LogoSha256Column = "LogoSha256";
    private const string LogoContentTypeColumn = "LogoContentType";
    private const string LogoContentColumn = "LogoContent";
    private const string ByteaColumnType = "bytea";

    /// <summary>Maps the settings table, required columns, length limits and the revision concurrency token.</summary>
    public void Configure(EntityTypeBuilder<BrandingProjectionRecord> entity)
    {
        entity.ToTable("settings", BrandingProjectionSchema.Name);
        entity.HasKey(projection => projection.Id).HasUniqueRule(AdminUniqueRules.LostRace);
        entity.Property(projection => projection.Id).ValueGeneratedNever();
        entity.Property(projection => projection.SourceEpoch).IsRequired();
        entity.Property(projection => projection.SourceRevision).IsRequired().IsConcurrencyToken();
        entity.Property(projection => projection.BrandName).HasMaxLength(MaxNameLength).IsRequired();
        entity.Property(projection => projection.PrimaryColor).HasMaxLength(MaxColorLength).IsRequired();
        entity.Property(projection => projection.AccentColor).HasMaxLength(MaxColorLength).IsRequired();
        entity.Property(projection => projection.BackgroundColor).HasMaxLength(MaxColorLength).IsRequired();
        entity.Property(projection => projection.TextColor).HasMaxLength(MaxColorLength).IsRequired();
        entity.Property(projection => projection.HeadingFontFamily).HasMaxLength(MaxNameLength).IsRequired();
        entity.Property(projection => projection.BodyFontFamily).HasMaxLength(MaxNameLength).IsRequired();
        entity.Property(projection => projection.LogoUri).HasMaxLength(MaxLogoUriLength);
        entity.Property(projection => projection.LogoSha256).HasColumnName(LogoSha256Column).HasMaxLength(Sha256HexLength);
        entity.Property(projection => projection.LogoContentType).HasColumnName(LogoContentTypeColumn).HasMaxLength(MaxContentTypeLength);
        entity.Property(projection => projection.LogoContent).HasColumnName(LogoContentColumn).HasColumnType(ByteaColumnType);
    }
}
