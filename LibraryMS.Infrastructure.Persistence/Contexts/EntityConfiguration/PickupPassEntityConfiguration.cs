using LibraryMS.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LibraryMS.Infrastructure.Persistence.Contexts.EntityConfiguration
{
    public class PickupPassEntityConfiguration : IEntityTypeConfiguration<PickupPass>
    {
        public void Configure(EntityTypeBuilder<PickupPass> builder)
        {
            #region Basic configuration
            builder.HasKey(p => p.PickupPassId);
            builder.ToTable("PickupPasses");
            #endregion

            #region Property configurations
            builder.Property(p => p.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            builder.Property(p => p.EncryptedToken)
                .IsRequired();

            builder.Property(p => p.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .ValueGeneratedOnAdd();

            builder.Property(p => p.UsedAt)
                .IsRequired(false);

            builder.Property(p => p.RevokedAt)
                .IsRequired(false);
            #endregion

            #region Relationships
            builder.HasOne(p => p.BorrowingRequest)
                .WithMany(br => br.PickupPasses)
                .HasForeignKey(p => p.BorrowingRequestId)
                .OnDelete(DeleteBehavior.Cascade);
            #endregion

            #region Indexes
            builder.HasIndex(p => p.TokenHash)
                .IsUnique();

            builder.HasIndex(p => p.BorrowingRequestId)
                .IsUnique()
                .HasFilter("\"RevokedAt\" IS NULL AND \"UsedAt\" IS NULL");
            #endregion
        }
    }
}
