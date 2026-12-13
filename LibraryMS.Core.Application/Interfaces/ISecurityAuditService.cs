using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.SecurityAudit;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface ISecurityAuditService
    {
        Task RecordAsync(string actorUserId, string targetUserId, string action, string outcome = "Succeeded");
        Task<PaginatedResult<SecurityAuditEventDto>> GetAllAsync(int page = 1, int limit = 25);
    }
}
