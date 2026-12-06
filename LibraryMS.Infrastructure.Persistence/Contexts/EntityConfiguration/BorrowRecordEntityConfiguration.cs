using LibraryMS.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LibraryMS.Infrastructure.Persistence.Contexts.EntityConfiguration
{
    public class BorrowRecordEntityConfiguration : IEntityTypeConfiguration<BorrowRecord>
    {
        public void Configure(EntityTypeBuilder<BorrowRecord> builder)
        {
            #region Basic configuration
            builder.HasKey(br => br.BorrowRecordId);
            builder.ToTable("BorrowRecords");
            #endregion

            #region Property configurations
            builder.Property(e => e.CreatedAt)
             .HasDefaultValueSql("CURRENT_TIMESTAMP")
             .ValueGeneratedOnAdd();

            builder.Property(br => br.ReceiptId)
                .IsRequired();

            builder.Property(br => br.ProcessedByUserId)
                .HasMaxLength(450)
                .IsRequired(false);

            builder.Property(br => br.ReturnedByUserId)
                .HasMaxLength(450)
                .IsRequired(false);

            builder.HasQueryFilter(br => br.DeletedAt == null);

            #endregion

            #region Relationships
            builder.HasOne(br => br.BorrowingRequest)
                .WithOne(r => r.BorrowRecord)
                .HasForeignKey<BorrowRecord>(br => br.BorrowingRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            #endregion

            #region Indexes
            builder.HasIndex(br => br.ReceiptId)
                .IsUnique();

            builder.HasIndex(br => br.BorrowingRequestId)
                .IsUnique()
                .HasFilter("\"BorrowingRequestId\" IS NOT NULL");

            builder.HasIndex(br => new { br.UserId, br.ReturnDate });
            builder.HasIndex(br => new { br.BookId, br.ReturnDate });
            builder.HasIndex(br => new { br.UserId, br.BookId })
                .IsUnique()
                .HasFilter("\"ReturnDate\" IS NULL AND \"DeletedAt\" IS NULL")
                .HasDatabaseName("IX_BorrowRecords_UserId_BookId_Active");
            #endregion
        }
    }
}
