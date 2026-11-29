namespace LibraryMS.Core.Domain.Entities
{
    public class PickupPass
    {
        public int PickupPassId { get; set; }
        public int BorrowingRequestId { get; set; }
        public required string TokenHash { get; set; }
        public required string EncryptedToken { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UsedAt { get; set; }
        public DateTime? RevokedAt { get; set; }

        // Navigation properties
        public BorrowingRequest? BorrowingRequest { get; set; }
    }
}
