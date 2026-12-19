namespace LibraryMS.Core.Application.Dtos.BorrowingRequest
{
    public class PickupPassDto
    {
        public int PickupPassId { get; set; }
        public int BorrowingRequestId { get; set; }
        public string? Token { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }
}
