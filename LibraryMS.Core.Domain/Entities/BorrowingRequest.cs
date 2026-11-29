using LibraryMS.Core.Domain.Common.Enum;

namespace LibraryMS.Core.Domain.Entities
{
    public class BorrowingRequest
    {
        public int BorrowingRequestId { get; set; }
        public required string UserId { get; set; }
        public int BookId { get; set; }
        public BorrowingRequestStatus Status { get; set; } = BorrowingRequestStatus.Pending;
        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
        public string? ReviewedByUserId { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public DateTime? PickupExpiresAt { get; set; }
        public string? RejectionReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        public Book? Book { get; set; }
        public ICollection<PickupPass> PickupPasses { get; set; } = new List<PickupPass>();
        public BorrowRecord? BorrowRecord { get; set; }
    }
}
