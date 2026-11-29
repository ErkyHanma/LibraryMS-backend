using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LibraryMS.Infrastructure.Persistence.Contexts.EntityConfiguration
{
    public class BorrowingRequestEntityConfiguration : IEntityTypeConfiguration<BorrowingRequest>
    {
        public void Configure(EntityTypeBuilder<BorrowingRequest> builder)
        {
            #region Basic configuration
            builder.HasKey(br => br.BorrowingRequestId);
            builder.ToTable("BorrowingRequests");
            #endregion

            #region Property configurations
            builder.Property(br => br.UserId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(br => br.Status)
                .IsRequired()
                .HasDefaultValue(BorrowingRequestStatus.Pending);

            builder.Property(br => br.RequestedAt)
                .IsRequired();

            builder.Property(br => br.ReviewedByUserId)
                .HasMaxLength(450)
                .IsRequired(false);

            builder.Property(br => br.RejectionReason)
                .HasMaxLength(500)
                .IsRequired(false);

            builder.Property(br => br.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .ValueGeneratedOnAdd();

            builder.Property(br => br.UpdatedAt)
                .IsRequired(false);
            #endregion

            #region Relationships
            builder.HasOne(br => br.Book)
                .WithMany(b => b.BorrowingRequests)
                .HasForeignKey(br => br.BookId)
                .OnDelete(DeleteBehavior.Restrict);
            #endregion

            #region Indexes
            builder.HasIndex(br => new { br.UserId, br.BookId })
                .IsUnique()
                .HasFilter("\"Status\" IN (1, 2)");

            builder.HasIndex(br => new { br.UserId, br.Status });
            builder.HasIndex(br => new { br.BookId, br.Status });
            #endregion
        }
    }
}
