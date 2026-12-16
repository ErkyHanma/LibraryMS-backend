using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Core.Application.Services
{
    public class BorrowingRequestExpiryService : IBorrowingRequestExpiryService
    {
        private readonly IBorrowingRequestRepository _borrowingRequestRepository;
        private readonly IUserService _userService;
        private readonly IBorrowingNotificationService _borrowingNotificationService;
        private readonly ILogger<BorrowingRequestExpiryService> _logger;

        public BorrowingRequestExpiryService(
            IBorrowingRequestRepository borrowingRequestRepository,
            IUserService userService,
            IBorrowingNotificationService borrowingNotificationService,
            ILogger<BorrowingRequestExpiryService> logger)
        {
            _borrowingRequestRepository = borrowingRequestRepository;
            _userService = userService;
            _borrowingNotificationService = borrowingNotificationService;
            _logger = logger;
        }

        public async Task ExpireDueAsync()
        {
            var expiredRequests = await _borrowingRequestRepository.ExpireDueAsync(DateTime.UtcNow);

            foreach (var request in expiredRequests)
            {
                try
                {
                    var member = await _userService.GetById(request.UserId);

                    if (member == null)
                    {
                        _logger.LogWarning(
                            "Skipping expiry email for borrowing request {BorrowingRequestId} because member {MemberId} was not found.",
                            request.BorrowingRequestId,
                            request.UserId);
                        continue;
                    }

                    await _borrowingNotificationService.SendRequestExpiredAsync(
                        member,
                        request.Book?.Title ?? "Unknown title",
                        request.PickupExpiresAt);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to process expiry notification for borrowing request {BorrowingRequestId}.",
                        request.BorrowingRequestId);
                }
            }
        }
    }
}
