using LibraryMS.Core.Application.Dtos.User;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface ICheckoutEligibilityService
    {
        Task<UserDto> EnsureMemberCanBorrowAsync(string userId);
        Task EnsureNoActiveLoanAsync(string userId, int bookId);
        Task EnsureNoOpenRequestAsync(string userId, int bookId, string? conflictMessage = null);
    }
}
