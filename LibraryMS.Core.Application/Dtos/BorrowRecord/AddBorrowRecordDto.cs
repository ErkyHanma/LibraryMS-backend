namespace LibraryMS.Core.Application.Dtos.BorrowRecord
{
    public class AddBorrowRecordDto
    {
        public required string UserId { get; set; }
        public int BookId { get; set; }
        public string? ProcessedByUserId { get; set; }
        public DateTime BorrowDate { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
