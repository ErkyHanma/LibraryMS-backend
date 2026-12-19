namespace LibraryMS.Infrastructure.Identity.Entities
{
    public class StaffInvitation
    {
        public Guid Id { get; set; }
        public required string UserId { get; set; }
        public required string InvitedByUserId { get; set; }
        public required string TokenHash { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime LastSentAtUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime? AcceptedAtUtc { get; set; }
        public DateTime? RevokedAtUtc { get; set; }

        public User? User { get; set; }
    }
}
