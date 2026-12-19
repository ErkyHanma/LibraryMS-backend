using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Core.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryMS.Core.Application.Services
{
    public class CheckoutEligibilityService : ICheckoutEligibilityService
    {
        private readonly IUserService _userService;
        private readonly IBorrowRecordRepository _borrowRecordRepository;
        private readonly IBorrowingRequestRepository _borrowingRequestRepository;
        private readonly IBorrowingRequestExpiryService _borrowingRequestExpiryService;
        private readonly LoanPolicy _loanPolicy;

        public CheckoutEligibilityService(
            IUserService userService,
            IBorrowRecordRepository borrowRecordRepository,
            IBorrowingRequestRepository borrowingRequestRepository,
            IBorrowingRequestExpiryService borrowingRequestExpiryService,
            IOptions<LoanPolicy> loanPolicy)
        {
            _userService = userService;
            _borrowRecordRepository = borrowRecordRepository;
            _borrowingRequestRepository = borrowingRequestRepository;
            _borrowingRequestExpiryService = borrowingRequestExpiryService;
            _loanPolicy = loanPolicy.Value;
        }

        public async Task<UserDto> EnsureMemberCanBorrowAsync(string userId)
        {
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var user = await _userService.GetById(userId)
                ?? throw ApiException.NotFound("Member not found.");

            if (user.Role != Roles.User)
                throw ApiException.Forbidden("Only approved library members can borrow books.");

            if (user.Status == UserStatus.Pending)
                throw ApiException.Forbidden("This account is awaiting approval and cannot borrow yet.");

            if (user.Status == UserStatus.Blocked)
                throw ApiException.Forbidden("This account is blocked and cannot borrow books.");

            if (user.Status != UserStatus.Approved)
                throw ApiException.Forbidden("This account is not approved for borrowing.");

            var activeLoans = await _borrowRecordRepository
                .GetAllQuery()
                .CountAsync(br => br.UserId == userId && br.ReturnDate == null);

            var openRequests = await _borrowingRequestRepository
                .GetAllQuery()
                .CountAsync(br =>
                    br.UserId == userId &&
                    (br.Status == BorrowingRequestStatus.Pending ||
                     br.Status == BorrowingRequestStatus.Approved));

            if (activeLoans + openRequests >= _loanPolicy.MaxActiveBorrows)
                throw ApiException.BadRequest(
                    $"This account has reached the borrowing limit of {_loanPolicy.MaxActiveBorrows} items, including open requests.");

            return user;
        }

        public async Task EnsureNoActiveLoanAsync(string userId, int bookId)
        {
            var hasActiveLoan = await _borrowRecordRepository
                .GetAllQuery()
                .AnyAsync(br =>
                    br.UserId == userId &&
                    br.BookId == bookId &&
                    br.ReturnDate == null);

            if (hasActiveLoan)
                throw ApiException.Conflict("This account already has this title on loan.");
        }

        public async Task EnsureNoOpenRequestAsync(
            string userId,
            int bookId,
            string? conflictMessage = null)
        {
            var hasOpenRequest = await _borrowingRequestRepository
                .GetAllQuery()
                .AnyAsync(br =>
                    br.UserId == userId &&
                    br.BookId == bookId &&
                    (br.Status == BorrowingRequestStatus.Pending ||
                     br.Status == BorrowingRequestStatus.Approved));

            if (hasOpenRequest)
                throw ApiException.Conflict(
                    conflictMessage ?? "This account already has a pending or approved request for this title.");
        }
    }
}
