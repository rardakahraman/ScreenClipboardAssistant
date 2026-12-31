using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenClipboardAssistant.Domain.Entities;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for <see cref="CaptureImage"/>.
/// </summary>
public sealed class CaptureImageConfiguration : IEntityTypeConfiguration<CaptureImage>
{
    public void Configure(EntityTypeBuilder<CaptureImage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(i => i.Id);

        builder.Property(i => i.FileName)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(i => i.ContentType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(i => i.SizeBytes)
            .IsRequired();

        builder.Property(i => i.ImageData)
            .IsRequired();

        builder.HasOne(i => i.CaptureRecord)
            .WithMany(c => c.Images)
            .HasForeignKey(i => i.CaptureRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => i.CaptureRecordId);
    }
}
