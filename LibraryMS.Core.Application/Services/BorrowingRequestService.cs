using AutoMapper;
using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.BorrowingRequest;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Core.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryMS.Core.Application.Services
{
    public class BorrowingRequestService : IBorrowingRequestService
    {
        private readonly IBorrowingRequestRepository _borrowingRequestRepository;
        private readonly IBookRepository _bookRepository;
        private readonly IUserService _userService;
        private readonly IValidationService _validationService;
        private readonly ICheckoutEligibilityService _checkoutEligibility;
        private readonly IBorrowingRequestExpiryService _borrowingRequestExpiryService;
        private readonly IBorrowingNotificationService _borrowingNotificationService;
        private readonly IPickupPassTokenService _pickupPassTokenService;
        private readonly IMapper _mapper;
        private readonly LoanPolicy _loanPolicy;

        public BorrowingRequestService(
            IBorrowingRequestRepository borrowingRequestRepository,
            IBookRepository bookRepository,
            IUserService userService,
            IValidationService validationService,
            ICheckoutEligibilityService checkoutEligibility,
            IBorrowingRequestExpiryService borrowingRequestExpiryService,
            IBorrowingNotificationService borrowingNotificationService,
            IPickupPassTokenService pickupPassTokenService,
            IMapper mapper,
            IOptions<LoanPolicy> loanPolicy)
        {
            _borrowingRequestRepository = borrowingRequestRepository;
            _bookRepository = bookRepository;
            _userService = userService;
            _validationService = validationService;
            _checkoutEligibility = checkoutEligibility;
            _borrowingRequestExpiryService = borrowingRequestExpiryService;
            _borrowingNotificationService = borrowingNotificationService;
            _pickupPassTokenService = pickupPassTokenService;
            _mapper = mapper;
            _loanPolicy = loanPolicy.Value;
        }

        public async Task<PaginatedResult<BorrowingRequestDto>> GetAllAsync(
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10,
            Roles actorRole = Roles.Admin)
        {
            NormalizePagination(ref page, ref limit);
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var query = _borrowingRequestRepository
                .GetAllQueryWithInclude(["Book.BookCategories.Category", "PickupPasses"]);

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                query = query.Where(request => memberIds.Contains(request.UserId));
            }

            query = ApplyStatusFilter(query, status);
            query = await ApplySearchFilterAsync(query, search, actorRole);

            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);

            query = order?.ToLower() == "asc"
                ? query.OrderBy(br => br.RequestedAt)
                : query.OrderByDescending(br => br.RequestedAt);

            var items = await query
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();

            var listDtos = new List<BorrowingRequestDto>();

            foreach (var item in items)
                listDtos.Add(await MapToDtoAsync(item, includeToken: false));

            return new PaginatedResult<BorrowingRequestDto>
            {
                Data = listDtos,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = totalPages
                }
            };
        }

        public async Task<PaginatedResult<BorrowingRequestDto>> GetMineAsync(
            string userId,
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10)
        {
            NormalizePagination(ref page, ref limit);
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var query = _borrowingRequestRepository
                .GetAllQueryWithInclude(["Book.BookCategories.Category", "PickupPasses"])
                .Where(br => br.UserId == userId);

            query = ApplyStatusFilter(query, status);
            query = await ApplySearchFilterAsync(query, search);

            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);

            query = order?.ToLower() == "asc"
                ? query.OrderBy(br => br.RequestedAt)
                : query.OrderByDescending(br => br.RequestedAt);

            var items = await query
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();

            var listDtos = new List<BorrowingRequestDto>();

            foreach (var item in items)
                listDtos.Add(await MapToDtoAsync(item, includeToken: false));

            return new PaginatedResult<BorrowingRequestDto>
            {
                Data = listDtos,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = totalPages
                }
            };
        }

        public async Task<BorrowingRequestDto?> GetByIdAsync(int id, string currentUserId, Roles actorRole)
        {
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var request = await _borrowingRequestRepository.GetByIdWithDetailsAsync(id);

            if (request == null)
                return null;

            var canViewAllRequests = actorRole == Roles.Admin || actorRole == Roles.Librarian;
            if (!canViewAllRequests && request.UserId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to view this borrowing request.");

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                if (!memberIds.Contains(request.UserId))
                    throw ApiException.NotFound("Borrowing request not found.");
            }

            return await MapToDtoAsync(request, includeToken: false);
        }

        public async Task<BorrowingRequestDto> CreateAsync(CreateBorrowingRequestDto dto, string userId)
        {
            await _validationService.ValidateAsync(dto);

            await _checkoutEligibility.EnsureMemberCanBorrowAsync(userId);

            var book = await _bookRepository.GetByIdAsync(dto.BookId)
                ?? throw ApiException.NotFound($"Book with ID {dto.BookId} not found");

            await _checkoutEligibility.EnsureNoActiveLoanAsync(userId, dto.BookId);
            await _checkoutEligibility.EnsureNoOpenRequestAsync(userId, dto.BookId);

            var now = DateTime.UtcNow;

            var request = new BorrowingRequest
            {
                UserId = userId,
                BookId = dto.BookId,
                Status = BorrowingRequestStatus.Pending,
                RequestedAt = now,
                CreatedAt = now
            };

            await _borrowingRequestRepository.AddAsync(request);

            request.Book = book;

            return await MapToDtoAsync(request, includeToken: false);
        }

        public async Task<BorrowingRequestDto> ApproveAsync(int id, string actorUserId, Roles actorRole)
        {
            var request = await _borrowingRequestRepository.GetByIdWithDetailsAsync(id)
                ?? throw ApiException.NotFound($"Borrowing request with ID {id} not found.");

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                if (!memberIds.Contains(request.UserId))
                    throw ApiException.NotFound("Borrowing request not found.");
            }

            if (request.Status != BorrowingRequestStatus.Pending)
                throw ApiException.Conflict("Only pending requests can be approved.");

            var member = await _userService.GetById(request.UserId);
            if (member == null)
                throw ApiException.NotFound("The requesting member was not found.");

            if (member.Role != Roles.User)
                throw ApiException.Conflict("Only library members can have requests approved.");

            if (member.Status != UserStatus.Approved)
                throw ApiException.Conflict("Only approved library members can have requests approved.");

            var now = DateTime.UtcNow;
            var pickupExpiresAt = now.AddDays(_loanPolicy.PickupWindowDays);
            var token = _pickupPassTokenService.Generate();

            var pickupPass = new PickupPass
            {
                TokenHash = token.Hash,
                EncryptedToken = token.Encrypted,
                CreatedAt = now
            };

            var updatedRequest = await _borrowingRequestRepository.ApproveAsync(
                id,
                actorUserId,
                now,
                pickupExpiresAt,
                pickupPass);

            await _borrowingNotificationService.SendRequestApprovedAsync(
                member,
                updatedRequest.Book?.Title ?? "your requested book",
                pickupExpiresAt);

            return await MapToDtoAsync(updatedRequest, includeToken: true);
        }

        public async Task<BorrowingRequestDto> RejectAsync(
            int id,
            string actorUserId,
            RejectBorrowingRequestDto dto,
            Roles actorRole)
        {
            await _validationService.ValidateAsync(dto);

            var request = await _borrowingRequestRepository.GetByIdWithDetailsAsync(id)
                ?? throw ApiException.NotFound($"Borrowing request with ID {id} not found.");

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                if (!memberIds.Contains(request.UserId))
                    throw ApiException.NotFound("Borrowing request not found.");
            }

            if (request.Status != BorrowingRequestStatus.Pending)
                throw ApiException.Conflict("Only pending requests can be rejected.");

            var updatedRequest = await _borrowingRequestRepository.RejectAsync(
                id,
                actorUserId,
                DateTime.UtcNow,
                dto.RejectionReason);

            var member = await _userService.GetById(updatedRequest.UserId);

            if (member != null)
            {
                await _borrowingNotificationService.SendRequestRejectedAsync(
                    member,
                    updatedRequest.Book?.Title ?? "your requested book",
                    updatedRequest.RejectionReason);
            }

            return await MapToDtoAsync(updatedRequest, includeToken: false);
        }

        public async Task<BorrowingRequestDto> CancelAsync(int id, string userId)
        {
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var request = await _borrowingRequestRepository.GetByIdWithDetailsAsync(id)
                ?? throw ApiException.NotFound($"Borrowing request with ID {id} not found.");

            if (request.UserId != userId)
                throw ApiException.Forbidden("You are not allowed to cancel this borrowing request.");

            if (request.Status != BorrowingRequestStatus.Pending &&
                request.Status != BorrowingRequestStatus.Approved)
                throw ApiException.Conflict("Only pending or approved requests can be cancelled.");

            var now = DateTime.UtcNow;

            if (request.Status == BorrowingRequestStatus.Approved &&
                request.PickupExpiresAt != null &&
                request.PickupExpiresAt < now)
            {
                await _borrowingRequestExpiryService.ExpireDueAsync();
                throw ApiException.Conflict("The pickup window for this request has expired.");
            }

            var updatedRequest = await _borrowingRequestRepository.CancelAsync(id, now);

            return await MapToDtoAsync(updatedRequest, includeToken: false);
        }

        public async Task<PickupPassDto> GetPickupPassAsync(int id, string currentUserId, Roles actorRole)
        {
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var request = await _borrowingRequestRepository.GetByIdWithDetailsAsync(id)
                ?? throw ApiException.NotFound($"Borrowing request with ID {id} not found.");

            var canViewAllRequests = actorRole == Roles.Admin || actorRole == Roles.Librarian;
            if (!canViewAllRequests && request.UserId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to view this pickup pass.");

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                if (!memberIds.Contains(request.UserId))
                    throw ApiException.NotFound("Borrowing request not found.");
            }

            if (request.Status != BorrowingRequestStatus.Approved)
                throw ApiException.Conflict("A pickup pass is only available for approved requests.");

            if (request.PickupExpiresAt != null && request.PickupExpiresAt < DateTime.UtcNow)
                throw ApiException.Conflict("The pickup window for this request has expired.");

            var pickupPass = await _borrowingRequestRepository.GetActivePickupPassByRequestIdAsync(id)
                ?? throw ApiException.NotFound("No active pickup pass was found for this request.");

            return new PickupPassDto
            {
                PickupPassId = pickupPass.PickupPassId,
                BorrowingRequestId = pickupPass.BorrowingRequestId,
                Token = _pickupPassTokenService.Decrypt(pickupPass.EncryptedToken),
                CreatedAt = pickupPass.CreatedAt,
                UsedAt = pickupPass.UsedAt,
                RevokedAt = pickupPass.RevokedAt,
                ExpiresAt = request.PickupExpiresAt
            };
        }

        public async Task<BorrowRecordDto> CheckoutAsync(CheckoutPickupPassDto dto, string actorUserId)
        {
            await _validationService.ValidateAsync(dto);

            var now = DateTime.UtcNow;
            await _borrowingRequestExpiryService.ExpireDueAsync();

            var token = string.Concat(dto.Token.Where(character => !char.IsWhiteSpace(character)));
            var tokenHash = _pickupPassTokenService.ComputeHash(token);

            var pickupPass = await _borrowingRequestRepository
                .GetActivePickupPassByTokenHashAsync(tokenHash)
                ?? throw ApiException.BadRequest("Invalid or expired pickup pass.");

            var request = pickupPass.BorrowingRequest
                ?? throw ApiException.NotFound("Borrowing request not found.");

            if (request.Status != BorrowingRequestStatus.Approved)
                throw ApiException.Conflict("Only approved requests can be checked out.");

            if (request.PickupExpiresAt != null && request.PickupExpiresAt < now)
            {
                await _borrowingRequestExpiryService.ExpireDueAsync();
                throw ApiException.Conflict("The pickup window for this request has expired.");
            }

            var user = await _userService.GetById(request.UserId)
                ?? throw ApiException.NotFound("User associated with this request was not found.");

            if (user.Role != Roles.User)
                throw ApiException.Forbidden("Only member accounts can be checked out.");

            if (user.Status != UserStatus.Approved)
                throw ApiException.Forbidden("The user account is not approved and cannot borrow books.");

            await _checkoutEligibility.EnsureNoActiveLoanAsync(request.UserId, request.BookId);

            var receiptId = $"BR-{now:yyyyMMdd}-{Guid.NewGuid():N}";
            var dueDate = now.AddDays(_loanPolicy.LoanDays);

            var borrowRecord = await _borrowingRequestRepository.CheckoutAsync(
                pickupPass.PickupPassId,
                actorUserId,
                now,
                receiptId,
                dueDate);

            var book = borrowRecord.Book ?? await _bookRepository.GetByIdAsync(borrowRecord.BookId)
                ?? throw ApiException.NotFound($"Book with ID {borrowRecord.BookId} not found");

            await _borrowingNotificationService.SendLoanCheckedOutAsync(
                user,
                book.Title,
                borrowRecord.DueDate,
                borrowRecord.ReceiptId);

            return new BorrowRecordDto
            {
                BorrowRecordId = borrowRecord.BorrowRecordId,
                ReceiptId = borrowRecord.ReceiptId,
                BorrowingRequestId = borrowRecord.BorrowingRequestId,
                ProcessedByUserId = borrowRecord.ProcessedByUserId,
                ReturnedByUserId = borrowRecord.ReturnedByUserId,
                BorrowDate = borrowRecord.BorrowDate,
                DueDate = borrowRecord.DueDate,
                ReturnDate = borrowRecord.ReturnDate,
                CreatedAt = borrowRecord.CreatedAt,
                UpdatedAt = borrowRecord.UpdatedAt,
                Book = _mapper.Map<BookDto>(book),
                User = ToCirculationMember(user)
            };
        }

        private async Task<BorrowingRequestDto> MapToDtoAsync(BorrowingRequest request, bool includeToken)
        {
            var user = await _userService.GetById(request.UserId);

            UserDto? reviewer = null;

            if (!string.IsNullOrWhiteSpace(request.ReviewedByUserId))
                reviewer = await _userService.GetById(request.ReviewedByUserId);

            var activePickupPass = request.PickupPasses?
                .Where(p => p.UsedAt == null && p.RevokedAt == null)
                .OrderByDescending(p => p.CreatedAt)
                .FirstOrDefault();

            PickupPassDto? pickupPassDto = null;

            if (activePickupPass != null)
            {
                pickupPassDto = new PickupPassDto
                {
                    PickupPassId = activePickupPass.PickupPassId,
                    BorrowingRequestId = activePickupPass.BorrowingRequestId,
                    Token = includeToken
                        ? _pickupPassTokenService.Decrypt(activePickupPass.EncryptedToken)
                        : null,
                    CreatedAt = activePickupPass.CreatedAt,
                    UsedAt = activePickupPass.UsedAt,
                    RevokedAt = activePickupPass.RevokedAt,
                    ExpiresAt = request.PickupExpiresAt
                };
            }

            return new BorrowingRequestDto
            {
                BorrowingRequestId = request.BorrowingRequestId,
                BookId = request.BookId,
                Book = request.Book != null ? _mapper.Map<BookDto>(request.Book) : null,
                User = user == null ? null : ToCirculationMember(user),
                Status = request.Status,
                RequestedAt = request.RequestedAt,
                ReviewedBy = reviewer == null ? null : ToCirculationMember(reviewer),
                ReviewedAt = request.ReviewedAt,
                PickupExpiresAt = request.PickupExpiresAt,
                RejectionReason = request.RejectionReason,
                CancelledAt = request.CancelledAt,
                CreatedAt = request.CreatedAt,
                UpdatedAt = request.UpdatedAt,
                PickupPass = pickupPassDto
            };
        }

        private static CirculationMemberDto ToCirculationMember(UserDto user)
        {
            return new CirculationMemberDto
            {
                Id = user.Id,
                Name = user.Name,
                LastName = user.LastName,
                UniversityId = user.UniversityId
            };
        }

        private static void NormalizePagination(ref int page, ref int limit)
        {
            if (page < 1)
                page = 1;

            if (limit < 1)
                limit = 10;

            if (limit > 100)
                limit = 100;
        }

        private static IQueryable<BorrowingRequest> ApplyStatusFilter(
            IQueryable<BorrowingRequest> query,
            string? status)
        {
            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<BorrowingRequestStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                query = query.Where(br => br.Status == parsedStatus);
            }

            return query;
        }

        private async Task<IQueryable<BorrowingRequest>> ApplySearchFilterAsync(
            IQueryable<BorrowingRequest> query,
            string? search,
            Roles actorRole = Roles.User)
        {
            if (string.IsNullOrWhiteSpace(search))
                return query;

            var users = actorRole == Roles.Librarian
                ? await _userService.GetMemberUserIds(search)
                : await _userService.GetUserIds(search);

            return query.Where(br =>
                users.Contains(br.UserId) ||
                (br.Book != null &&
                 (br.Book.Title.ToLower().Contains(search.ToLower()) ||
                  br.Book.Author.ToLower().Contains(search.ToLower()))));
        }

    }
}
