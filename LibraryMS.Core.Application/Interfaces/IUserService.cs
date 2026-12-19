using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Domain.Common.Enum;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface IUserService
    {
        Task<PaginatedResult<UserDto>> GetAllAsync(string? search, string? status, string? order = "asc", bool? IsApproved = true, int page = 1, int limit = 10);
        Task<List<string>> GetUserIds(string? search);
        Task<List<string>> GetMemberUserIds(string? search);
        Task<PaginatedResult<CirculationMemberDto>> GetCirculationMembersAsync(string? search, int page = 1, int limit = 10);
        Task<PaginatedResult<UserListDto>> GetAllWithBorrowBookAsync(string? search, string? status, string? order = "asc", int page = 1, int limit = 10);
        Task<int> GetTotalUserCountAsync();
        Task<UserDto?> GetByEmail(string email);
        Task<UserDto?> GetById(string Id);
        Task<UserProfileDto?> GetProfileById(string Id, string currentUserId, bool isAdmin);
        Task<bool> ChangeStatus(string id, UserStatus status, string actorUserId);
        Task<bool> ChangeRole(string id, Roles role, string actorUserId);
        Task<UserDto> EditUserAsync(string id, EditUserDto dto, string currentUserId, bool isAdmin);
        Task DeleteAsync(string id);
    }
}
