using LibraryMS.Core.Application.Dtos.User;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface IBorrowingNotificationService
    {
        Task SendRequestApprovedAsync(
            UserDto member,
            string bookTitle,
            DateTime pickupExpiresAt);
        Task SendRequestRejectedAsync(
            UserDto member,
            string bookTitle,
            string? rejectionReason);
        Task SendRequestExpiredAsync(
            UserDto member,
            string bookTitle,
            DateTime? pickupExpiresAt);
        Task SendLoanCheckedOutAsync(
            UserDto member,
            string bookTitle,
            DateTime dueDate,
            string receiptId);
        Task SendLoanReturnedAsync(
            UserDto member,
            string bookTitle,
            DateTime returnDate,
            string receiptId);
    }
}
