using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.SecurityAudit;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.EntityFrameworkCore;

namespace LibraryMS.Infrastructure.Identity.Services
{
    public class SecurityAuditService : ISecurityAuditService
    {
        private readonly IdentityContext _context;

        public SecurityAuditService(IdentityContext context)
        {
            _context = context;
        }

        public async Task RecordAsync(
            string actorUserId,
            string targetUserId,
            string action,
            string outcome = "Succeeded")
        {
            _context.SecurityAuditEvents.Add(new SecurityAuditEvent
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                TargetUserId = targetUserId,
                Action = action,
                Outcome = outcome,
                OccurredAtUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
        }

        public async Task<PaginatedResult<SecurityAuditEventDto>> GetAllAsync(int page = 1, int limit = 25)
        {
            if (page < 1)
                page = 1;

            if (limit < 1)
                limit = 25;

            if (limit > 100)
                limit = 100;

            var query = _context.SecurityAuditEvents
                .OrderByDescending(auditEvent => auditEvent.OccurredAtUtc);

            var total = await query.CountAsync();
            var items = await query
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();

            var userIds = items
                .SelectMany(auditEvent => new[] { auditEvent.ActorUserId, auditEvent.TargetUserId })
                .Distinct()
                .ToList();

            var names = await _context.Users
                .Where(user => userIds.Contains(user.Id))
                .Select(user => new
                {
                    user.Id,
                    Name = user.Name + " " + user.LastName
                })
                .ToDictionaryAsync(user => user.Id, user => user.Name);

            var data = items.Select(auditEvent => new SecurityAuditEventDto
            {
                Id = auditEvent.Id,
                ActorUserId = auditEvent.ActorUserId,
                ActorName = names.GetValueOrDefault(auditEvent.ActorUserId, auditEvent.ActorUserId),
                TargetUserId = auditEvent.TargetUserId,
                TargetName = names.GetValueOrDefault(auditEvent.TargetUserId, auditEvent.TargetUserId),
                Action = auditEvent.Action,
                Outcome = auditEvent.Outcome,
                OccurredAtUtc = auditEvent.OccurredAtUtc
            }).ToList();

            return new PaginatedResult<SecurityAuditEventDto>
            {
                Data = data,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = (int)Math.Ceiling(total / (double)limit)
                }
            };
        }
    }
}
