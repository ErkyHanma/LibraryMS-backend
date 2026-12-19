namespace LibraryMS.Core.Application.Dtos.SecurityAudit
{
    public class SecurityAuditEventDto
    {
        public Guid Id { get; set; }
        public required string ActorUserId { get; set; }
        public required string ActorName { get; set; }
        public required string TargetUserId { get; set; }
        public required string TargetName { get; set; }
        public required string Action { get; set; }
        public required string Outcome { get; set; }
        public DateTime OccurredAtUtc { get; set; }
    }
}
