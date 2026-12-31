using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Infrastructure.Identity;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for <see cref="CaptureRecord"/>.
/// </summary>
public sealed class CaptureRecordConfiguration : IEntityTypeConfiguration<CaptureRecord>
{
    public void Configure(EntityTypeBuilder<CaptureRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(c => c.Id);

        builder.Property(c => c.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(c => c.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(c => c.SourceType)
            .IsRequired();

        builder.Property(c => c.RedactedOcrText)
            .HasMaxLength(32000);

        builder.Property(c => c.PromptUsed)
            .HasMaxLength(4000);

        builder.Property(c => c.AnalysisResult)
            .HasMaxLength(64000);

        builder.Property(c => c.CreatedAt)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.UserId, c.CreatedAt });
    }
}
