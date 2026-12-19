using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Domain.Common.Enum;

namespace LibraryMS.Core.Application.Dtos.BorrowingRequest
{
    public class BorrowingRequestDto
    {
        public int BorrowingRequestId { get; set; }
        public int BookId { get; set; }
        public BookDto? Book { get; set; }
        public CirculationMemberDto? User { get; set; }
        public BorrowingRequestStatus Status { get; set; }
        public DateTime RequestedAt { get; set; }
        public CirculationMemberDto? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public DateTime? PickupExpiresAt { get; set; }
        public string? RejectionReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public PickupPassDto? PickupPass { get; set; }
    }
}
