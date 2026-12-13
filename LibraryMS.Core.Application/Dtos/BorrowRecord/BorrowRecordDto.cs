using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.User;

namespace LibraryMS.Core.Application.Dtos.BorrowRecord
{
    public class BorrowRecordDto
    {
        public int BorrowRecordId { get; set; }
        public required CirculationMemberDto User { get; set; }
        public required BookDto Book { get; set; }
        public required string ReceiptId { get; set; }
        public int? BorrowingRequestId { get; set; }
        public string? ProcessedByUserId { get; set; }
        public string? ReturnedByUserId { get; set; }
        public DateTime BorrowDate { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? ReturnDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
