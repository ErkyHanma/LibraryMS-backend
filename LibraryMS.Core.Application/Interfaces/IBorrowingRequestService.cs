using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.BorrowingRequest;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Domain.Common.Enum;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface IBorrowingRequestService
    {
        Task<PaginatedResult<BorrowingRequestDto>> GetAllAsync(
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10,
            Roles actorRole = Roles.Admin);
        Task<PaginatedResult<BorrowingRequestDto>> GetMineAsync(
            string userId,
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10);
        Task<BorrowingRequestDto?> GetByIdAsync(int id, string currentUserId, Roles actorRole);
        Task<BorrowingRequestDto> CreateAsync(CreateBorrowingRequestDto dto, string userId);
        Task<BorrowingRequestDto> ApproveAsync(int id, string actorUserId, Roles actorRole);
        Task<BorrowingRequestDto> RejectAsync(int id, string actorUserId, RejectBorrowingRequestDto dto, Roles actorRole);
        Task<BorrowingRequestDto> CancelAsync(int id, string userId);
        Task<PickupPassDto> GetPickupPassAsync(int id, string currentUserId, Roles actorRole);
        Task<BorrowRecordDto> CheckoutAsync(CheckoutPickupPassDto dto, string adminId);
    }
}
