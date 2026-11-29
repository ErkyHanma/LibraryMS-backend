using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.BorrowingRequest;
using LibraryMS.Core.Application.Dtos.BorrowRecord;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface IBorrowingRequestService
    {
        Task<PaginatedResult<BorrowingRequestDto>> GetAllAsync(
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10);
        Task<PaginatedResult<BorrowingRequestDto>> GetMineAsync(
            string userId,
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10);
        Task<BorrowingRequestDto?> GetByIdAsync(int id, string currentUserId, bool isAdmin);
        Task<BorrowingRequestDto> CreateAsync(CreateBorrowingRequestDto dto, string userId);
        Task<BorrowingRequestDto> ApproveAsync(int id, string adminId);
        Task<BorrowingRequestDto> RejectAsync(int id, string adminId, RejectBorrowingRequestDto dto);
        Task<BorrowingRequestDto> CancelAsync(int id, string userId);
        Task<PickupPassDto> GetPickupPassAsync(int id, string currentUserId, bool isAdmin);
        Task<BorrowRecordDto> CheckoutAsync(CheckoutPickupPassDto dto, string adminId);
    }
}
