namespace LibraryMS.Infrastructure.Identity.Entities
{
    public class SecurityAuditEvent
    {
        public Guid Id { get; set; }
        public required string ActorUserId { get; set; }
        public required string TargetUserId { get; set; }
        public required string Action { get; set; }
        public required string Outcome { get; set; }
        public DateTime OccurredAtUtc { get; set; }
    }
}
