using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Infrastructure.Identity;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for <see cref="PromptTemplate"/>.
/// </summary>
public sealed class PromptTemplateConfiguration : IEntityTypeConfiguration<PromptTemplate>
{
    public void Configure(EntityTypeBuilder<PromptTemplate> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId)
            .HasMaxLength(450)
            .IsRequired(false);

        builder.Property(p => p.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(p => p.PromptText)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(p => p.CreatedAt)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.UserId);
    }
}
