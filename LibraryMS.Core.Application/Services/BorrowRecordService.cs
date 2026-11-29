using AutoMapper;
using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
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
    public class BorrowRecordService : IBorrowRecordService
    {
        private readonly IBorrowRecordRepository _borrowRecordRepository;
        private readonly IUserService _userService;
        private readonly IValidationService _validationService;
        private readonly IMapper _mapper;
        private readonly LoanPolicy _loanPolicy;

        public BorrowRecordService(
            IBorrowRecordRepository borrowRecordRepository,
            IUserService userService,
            IValidationService validationService,
            IMapper mapper,
            IOptions<LoanPolicy> loanPolicy)
        {
            _borrowRecordRepository = borrowRecordRepository;
            _userService = userService;
            _validationService = validationService;
            _mapper = mapper;
            _loanPolicy = loanPolicy.Value;
        }


        public async Task<PaginatedResult<BorrowRecordDto>> GetAllAsync(string? search, string? status, string? order = "desc", int page = 1, int limit = 10)
        {
            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var query = _borrowRecordRepository
                .GetAllQueryWithInclude(["Book.BookCategories.Category"])
                .IgnoreQueryFilters()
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
                var users = await _userService.GetUserIds(search);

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
                    User = userDto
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
                    User = userDto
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
                User = userDto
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

            // Validate DTO
            await _validationService.ValidateAsync(dto);

            // check if user exists
            var userDto = await _userService.GetById(dto.UserId);
            if (userDto == null)
                throw ApiException.NotFound("User not found");

            if (userDto.Status == UserStatus.Pending)
                throw ApiException.Forbidden("Your account hasn't been aproved yet. You cannot perform this action");

            // check if the user can borrow another book
            var userBorrowedRecordCount = await _borrowRecordRepository
                .GetAllQuery().Where(br => br.UserId == dto.UserId && br.ReturnDate == null).CountAsync();

            if (userBorrowedRecordCount >= _loanPolicy.MaxActiveBorrows)
                throw ApiException.BadRequest("User has reached the maximum borrow limit");

            // check if the user has already borrowed the book and not returned it yet
            var borrowedRecord = await _borrowRecordRepository
                .GetAllQuery().FirstOrDefaultAsync(br => br.BookId == dto.BookId && br.UserId == dto.UserId && br.ReturnDate == null);

            if (borrowedRecord != null)
                throw ApiException.BadRequest("User has already borrow this record");

            BorrowRecord borrowRecord = _mapper.Map<BorrowRecord>(dto);
            borrowRecord.ReceiptId = $"BR-{borrowRecord.BorrowDate:yyyyMMdd}-{Guid.NewGuid():N}";
            borrowRecord.DueDate = borrowRecord.BorrowDate.AddDays(_loanPolicy.LoanDays);

            BorrowRecord? returnEntity = await _borrowRecordRepository.AddAsync(borrowRecord);

            if (returnEntity == null)
                return null;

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
                User = userDto
            };
        }

        public async Task<bool> ReturnBorrowedRecordAsync(int borrowRecordId, string currentUserId, bool isAdmin)
        {
            var borrowRecord = await _borrowRecordRepository.GetByIdAsync(borrowRecordId);

            if (borrowRecord == null)
                throw ApiException.NotFound($"Borrowed record with ID {borrowRecordId} not found");

            if (!isAdmin && borrowRecord.UserId != currentUserId)
                throw ApiException.Forbidden("You are not allowed to return this borrow record.");

            return await _borrowRecordRepository.ReturnBorrowedRecordAsync(borrowRecordId, currentUserId);
        }


    }
}
