using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ArticleApprovalHistoryConfiguration
    : IEntityTypeConfiguration<ArticleApprovalHistory>
{
    public void Configure(EntityTypeBuilder<ArticleApprovalHistory> builder)
    {
        builder.ToTable("article_approval_history");

        builder.HasKey(history => history.Id);

        builder.Property(history => history.Id)
            .HasColumnType("uuid");

        builder.Property(history => history.ArticleId)
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(history => history.ModeratorId)
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(history => history.CreatedAt)
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasOne<Article>()
            .WithMany()
            .HasForeignKey(history => history.ArticleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(history => history.ModeratorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(history => history.ArticleId);
        builder.HasIndex(history => history.ModeratorId);
    }
}
