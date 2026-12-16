using AutoMapper;
using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryMS.Core.Application.Services
{
    public class BorrowRecordService : IBorrowRecordService
    {
        private readonly IBorrowRecordRepository _borrowRecordRepository;
        private readonly IUserService _userService;
        private readonly IValidationService _validationService;
        private readonly ICheckoutEligibilityService _checkoutEligibility;
        private readonly IBorrowingNotificationService _borrowingNotificationService;
        private readonly IMapper _mapper;
        private readonly LoanPolicy _loanPolicy;

        public BorrowRecordService(
            IBorrowRecordRepository borrowRecordRepository,
            IUserService userService,
            IValidationService validationService,
            ICheckoutEligibilityService checkoutEligibility,
            IBorrowingNotificationService borrowingNotificationService,
            IMapper mapper,
            IOptions<LoanPolicy> loanPolicy)
        {
            _borrowRecordRepository = borrowRecordRepository;
            _userService = userService;
            _validationService = validationService;
            _checkoutEligibility = checkoutEligibility;
            _borrowingNotificationService = borrowingNotificationService;
            _mapper = mapper;
            _loanPolicy = loanPolicy.Value;
        }


        public async Task<PaginatedResult<BorrowRecordDto>> GetAllAsync(
            string? search,
            string? status,
            string? order = "desc",
            int page = 1,
            int limit = 10,
            Roles actorRole = Roles.Admin)
        {
            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var query = _borrowRecordRepository
                .GetAllQueryWithInclude(["Book.BookCategories.Category"])
                .IgnoreQueryFilters()
                .Where(br => br.DeletedAt == null);

            if (actorRole == Roles.Librarian)
            {
                var memberIds = await _userService.GetMemberUserIds(null);
                query = query
                    .Where(record => record.ReturnDate == null)
                    .Where(record => memberIds.Contains(record.UserId));
            }

            // Filter by status
            if (!string.IsNullOrEmpty(status))
                switch (status.ToLower())
                {
                    case "returned":
                        query = query.Where(br => br.ReturnDate != null);
                        break;
                    case "overdue":
                        query = query.Where(br => br.ReturnDate == null && br.DueDate < DateTime.UtcNow);
                        break;
                    case "late return":
                        query = query.Where(br => br.ReturnDate != null && br.ReturnDate > br.DueDate);
                        break;
                    case "borrowed":
                        query = query.Where(br => br.ReturnDate == null && br.DueDate >= DateTime.UtcNow);
                        break;
                    default:
                        break;
                }



            // search by book title, author or by users name or last name
            if (!string.IsNullOrEmpty(search))
            {
                // get IDs of users matching the search term (by name or last name)
                var users = actorRole == Roles.Librarian
                    ? await _userService.GetMemberUserIds(search)
                    : await _userService.GetUserIds(search);

                query = query.Where(br =>
                 users.Contains(br.UserId) ||
                    br.Book != null && (br.Book.Title.ToLower().Contains(search.ToLower()) ||
                     br.Book.Author.ToLower().Contains(search.ToLower())));
            }

            // Get total 
            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);

            // Apply ordering 
            query = order?.ToLower() == "asc"
                 ? query.OrderBy(c => c.CreatedAt)
                 : query.OrderByDescending(c => c.CreatedAt);

            var items = await query
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();


            var listDtos = new List<BorrowRecordDto>();

            foreach (var borrowRecord in items)
            {
                // get for each borrow record the user information
                var userDto = await _userService.GetById(borrowRecord.UserId);
                if (userDto == null)
                    continue;

                var dto = new BorrowRecordDto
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
                    Book = _mapper.Map<BookDto>(borrowRecord.Book),
                    User = ToCirculationMember(userDto)
                };

                if (actorRole == Roles.Librarian)
                {
                    dto.ReceiptId = string.Empty;
                    dto.BorrowingRequestId = null;
                    dto.ProcessedByUserId = null;
                    dto.ReturnedByUserId = null;
                    dto.CreatedAt = borrowRecord.BorrowDate;
                    dto.UpdatedAt = null;
                }

                listDtos.Add(dto);
            }

            return new PaginatedResult<BorrowRecordDto>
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

        public async Task<PaginatedResult<BorrowRecordDto>> GetAllByUserIdAsync(string userId, string currentUserId, bool isAdmin, string? search, string? status, string? order = "desc", int page = 1, int limit = 10)
        {
            if (!isAdmin && userId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to view this user's borrow records.");

            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var query = _borrowRecordRepository
               .GetAllQueryWithInclude(["Book.BookCategories.Category"])
               .IgnoreQueryFilters()
               .Where(br => br.UserId == userId)
               .Where(br => br.DeletedAt == null);


            // Filter by status
            if (!string.IsNullOrEmpty(status))
                switch (status.ToLower())
                {
                    case "returned":
                        query = query.Where(br => br.ReturnDate != null);
                        break;
                    case "overdue":
                        query = query.Where(br => br.ReturnDate == null && br.DueDate < DateTime.UtcNow);
                        break;
                    case "borrowed":
                        query = query.Where(br => br.ReturnDate == null && br.DueDate >= DateTime.UtcNow);
                        break;
                    default:
                        break;
                }

            // search by book title or author
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(br =>
                    br.Book != null && (br.Book.Title.ToLower().Contains(search.ToLower()) ||
                     br.Book.Author.ToLower().Contains(search.ToLower())));
            }

            // Get total
            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);


            // Apply ordering 
            query = order?.ToLower() == "asc"
                 ? query.OrderBy(c => c.CreatedAt)
                 : query.OrderByDescending(c => c.CreatedAt);

            var items = await query
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();


            var listDtos = new List<BorrowRecordDto>();

            foreach (var borrowRecord in items)
            {
                // get for each borrow record the user information
                var userDto = await _userService.GetById(borrowRecord.UserId);
                if (userDto == null)
                    continue;

                var dto = new BorrowRecordDto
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
                    Book = _mapper.Map<BookDto>(borrowRecord.Book),
                    User = ToCirculationMember(userDto)
                };

                listDtos.Add(dto);
            }

            return new PaginatedResult<BorrowRecordDto>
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

        public async Task<BorrowRecordDto?> GetById(int borrowRecordId, string currentUserId, bool isAdmin)
        {

            var borrowRecord = await _borrowRecordRepository
               .GetAllQueryWithInclude(["Book.BookCategories.Category"])
               .FirstOrDefaultAsync(br => br.BorrowRecordId == borrowRecordId);

            if (borrowRecord == null)
                return null;

            if (!isAdmin && borrowRecord.UserId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to view this borrow record.");

            // get the borrow record the user information
            var userDto = await _userService.GetById(borrowRecord.UserId);
            if (userDto == null)
                return null;

            var borrowRecordDto = new BorrowRecordDto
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
                Book = _mapper.Map<BookDto>(borrowRecord.Book),
                User = ToCirculationMember(userDto!)
            };


            return borrowRecordDto;
        }

        public async Task<BorrowRecordVerificationDto?> GetByReceiptIdAsync(string receiptId)
        {
            if (string.IsNullOrWhiteSpace(receiptId))
                return null;

            var normalizedReceiptId = receiptId.Trim();

            var borrowRecord = await _borrowRecordRepository
                .GetAllQueryWithInclude(["Book"])
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(br =>
                    br.ReceiptId == normalizedReceiptId &&
                    br.DeletedAt == null);

            if (borrowRecord == null)
                return null;

            var userDto = await _userService.GetById(borrowRecord.UserId);

            if (userDto == null)
                return null;

            return new BorrowRecordVerificationDto
            {
                BorrowRecordId = borrowRecord.BorrowRecordId,
                ReceiptId = borrowRecord.ReceiptId,
                UniversityId = userDto.UniversityId,
                UserFullName = $"{userDto.Name} {userDto.LastName}".Trim(),
                BookTitle = borrowRecord.Book?.Title ?? string.Empty,
                BookAuthor = borrowRecord.Book?.Author ?? string.Empty,
                BorrowDate = borrowRecord.BorrowDate,
                DueDate = borrowRecord.DueDate,
                ReturnDate = borrowRecord.ReturnDate,
                IsOverdue = borrowRecord.ReturnDate == null && borrowRecord.DueDate < DateTime.UtcNow
            };
        }

        public async Task<BorrowRecordDto?> AddBorrowRecordAsync(AddBorrowRecordDto dto)
        {
            await _validationService.ValidateAsync(dto);

            var userDto = await _checkoutEligibility.EnsureMemberCanBorrowAsync(dto.UserId);
            await _checkoutEligibility.EnsureNoActiveLoanAsync(dto.UserId, dto.BookId);
            await _checkoutEligibility.EnsureNoOpenRequestAsync(
                dto.UserId,
                dto.BookId,
                "This member already has a pending or approved request for this title. Use the reservation checkout instead.");

            BorrowRecord borrowRecord = _mapper.Map<BorrowRecord>(dto);
            borrowRecord.ReceiptId = $"BR-{borrowRecord.BorrowDate:yyyyMMdd}-{Guid.NewGuid():N}";
            borrowRecord.DueDate = borrowRecord.BorrowDate.AddDays(_loanPolicy.LoanDays);

            BorrowRecord? returnEntity = await _borrowRecordRepository.AddAsync(borrowRecord);

            if (returnEntity == null)
                return null;

            await _borrowingNotificationService.SendLoanCheckedOutAsync(
                userDto,
                returnEntity.Book?.Title ?? "your book",
                returnEntity.DueDate,
                returnEntity.ReceiptId);

            return new BorrowRecordDto
            {
                BorrowRecordId = returnEntity.BorrowRecordId,
                ReceiptId = borrowRecord.ReceiptId,
                BorrowingRequestId = returnEntity.BorrowingRequestId,
                ProcessedByUserId = returnEntity.ProcessedByUserId,
                ReturnedByUserId = returnEntity.ReturnedByUserId,
                BorrowDate = returnEntity.BorrowDate,
                DueDate = returnEntity.DueDate,
                ReturnDate = returnEntity.ReturnDate,
                CreatedAt = returnEntity.CreatedAt,
                UpdatedAt = returnEntity.UpdatedAt,
                Book = _mapper.Map<BookDto>(returnEntity.Book),
                User = ToCirculationMember(userDto)
            };
        }

        public async Task<bool> ReturnBorrowedRecordAsync(int borrowRecordId, string currentUserId, Roles actorRole)
        {
            var borrowRecord = await _borrowRecordRepository
                .GetAllQueryWithInclude(["Book"])
                .FirstOrDefaultAsync(br => br.BorrowRecordId == borrowRecordId);

            if (borrowRecord == null)
                throw ApiException.NotFound($"Borrowed record with ID {borrowRecordId} not found");

            if (actorRole != Roles.Admin && actorRole != Roles.Librarian && borrowRecord.UserId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to return this borrow record.");

            var returned = await _borrowRecordRepository.ReturnBorrowedRecordAsync(borrowRecordId, currentUserId);

            if (returned)
            {
                var member = await _userService.GetById(borrowRecord.UserId);

                if (member != null)
                {
                    await _borrowingNotificationService.SendLoanReturnedAsync(
                        member,
                        borrowRecord.Book?.Title ?? "your book",
                        borrowRecord.ReturnDate ?? DateTime.UtcNow,
                        borrowRecord.ReceiptId);
                }
            }

            return returned;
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


    }
}
