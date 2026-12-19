using LibraryMS.Core.Domain.Entities;
using LibraryMS.Infrastructure.Persistence.Repositories.Base;

namespace LibraryMS.Core.Domain.Interfaces.Repositories
{
    public interface IBorrowingRequestRepository : IGenericRepository<BorrowingRequest>
    {
        Task<BorrowingRequest?> GetByIdWithDetailsAsync(int id);
        Task<PickupPass?> GetActivePickupPassByTokenHashAsync(string tokenHash);
        Task<PickupPass?> GetActivePickupPassByRequestIdAsync(int borrowingRequestId);
        Task<BorrowingRequest> ApproveAsync(
            int borrowingRequestId,
            string reviewedByUserId,
            DateTime reviewedAt,
            DateTime pickupExpiresAt,
            PickupPass pickupPass);
        Task<BorrowingRequest> RejectAsync(
            int borrowingRequestId,
            string reviewedByUserId,
            DateTime reviewedAt,
            string? rejectionReason);
        Task<BorrowingRequest> CancelAsync(int borrowingRequestId, DateTime cancelledAt);
        Task<List<BorrowingRequest>> ExpireDueAsync(DateTime now);
        Task<BorrowRecord> CheckoutAsync(
            int pickupPassId,
            string processedByUserId,
            DateTime now,
            string receiptId,
            DateTime dueDate);
    }
}
