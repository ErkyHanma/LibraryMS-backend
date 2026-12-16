using AutoMapper;
using LibraryMS.Core.Application.Dtos.AccountRequest;
using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.Email;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Net;

namespace LibraryMS.Core.Application.Services
{
    public class AccountRequestService : IAccountRequestService
    {
        private readonly IAccountRequestRepository _accountRequestRepository;
        private readonly IUserService _userService;
        private readonly IEmailService _emailService;
        private readonly IEmailTemplateService _emailTemplateService;
        private readonly IMapper _mapper;
        private readonly IConfiguration _configuration;


        public AccountRequestService(IAccountRequestRepository accountRequestRepository, IUserService userService, IEmailService emailService, IEmailTemplateService emailTemplateService, IMapper mapper, IConfiguration configuration)
        {
            _accountRequestRepository = accountRequestRepository;
            _userService = userService;
            _emailService = emailService;
            _emailTemplateService = emailTemplateService;
            _mapper = mapper;
            _configuration = configuration;
        }

        // Get all account requests with search, pagination, filtering by status, and sorting
        public async Task<PaginatedResult<AccountRequestDto>> GetAllAsync(string? search, string? status, string? order = "desc", int page = 1, int limit = 10)
        {

            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var query = _accountRequestRepository.GetAllQuery();

            // Filter by status
            if (!string.IsNullOrEmpty(status))
                switch (status.ToLower())
                {
                    case "pending":
                        query = query.Where(ar => ar.Status == AccountRequestStatus.Pending);
                        break;
                    case "approved":
                        query = query.Where(ar => ar.Status == AccountRequestStatus.Approved);
                        break;
                    case "rejected":
                        query = query.Where(ar => ar.Status == AccountRequestStatus.Rejected);
                        break;
                    default:
                        break;
                }


            // search by users name or last name
            if (!string.IsNullOrEmpty(search))
            {
                // get IDs of users matching the search term (by name or last name)
                var users = await _userService.GetUserIds(search);
                query = query.Where(ar => users.Contains(ar.UserId));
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


            var listDtos = new List<AccountRequestDto>();

            foreach (var accountRequest in items)
            {
                // get for each borrow record the user information
                UserDto? userDto = await _userService.GetById(accountRequest.UserId);
                if (userDto == null)
                    continue;

                UserDto? reviewerUserDto = null;
                if (accountRequest.ReviewedBy != null)
                    reviewerUserDto = await _userService.GetById(accountRequest.ReviewedBy);

                var dto = new AccountRequestDto
                {
                    AccountRequestId = accountRequest.AccountRequestId,
                    RejectionReason = accountRequest.RejectionReason,
                    ReviewedAt = accountRequest.ReviewedAt,
                    ReviewedBy = reviewerUserDto,
                    CreatedAt = accountRequest.CreatedAt,
                    Status = accountRequest.Status,
                    User = userDto
                };

                listDtos.Add(dto);
            }

            return new PaginatedResult<AccountRequestDto>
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

        public async Task<AccountRequestDto?> GetByIdAsync(int id)
        {
            AccountRequest? entity = await _accountRequestRepository.GetByIdAsync(id);

            if (entity == null)
                return null;

            UserDto? userDto = await _userService.GetById(entity.UserId);
            if (userDto == null)
                return null;


            UserDto? reviewerUserDto = null;
            if (entity.ReviewedBy != null)
                reviewerUserDto = await _userService.GetById(entity.ReviewedBy);

            AccountRequestDto dto = _mapper.Map<AccountRequestDto>(entity);
            dto.User = userDto;
            dto.ReviewedBy = reviewerUserDto;

            return dto;
        }

        public async Task<bool> ChangeRequestStatusAsync(int accountRequestId, AccountRequestStatus status, string reviewerId, string? rejectionReason)
        {
            // Validate if account request exists
            var accountRequest = await _accountRequestRepository.GetByIdAsync(accountRequestId);
            if (accountRequest == null)
                throw ApiException.NotFound($"Account request with ID {accountRequestId} not found.");

            // Validate if the user who made the request exists
            var user = await _userService.GetById(accountRequest.UserId);
            if (user == null)
                throw ApiException.NotFound($"User associated with this request not found.");

            var updatedRequest = await _accountRequestRepository.ChangeStatus(accountRequestId, status, reviewerId, rejectionReason);
            if (updatedRequest == null)
                return false;

            // If request is approved, update user status
            if (status == AccountRequestStatus.Approved)
                await _userService.ChangeStatus(updatedRequest.UserId, UserStatus.Approved, reviewerId);

            // Send confirmation email
            var frontendUrl = _configuration["Frontend:Url"]?.TrimEnd('/') ?? string.Empty;
            var loginUrl = string.IsNullOrWhiteSpace(frontendUrl) ? "#" : $"{frontendUrl}/auth/login";
            var subject = status == AccountRequestStatus.Approved ? "Account Approved" : "Account Rejected";
            var body = status == AccountRequestStatus.Approved
                ? _emailTemplateService.Render("AccountApproved.html", new()
                    {
                        { "Name", WebUtility.HtmlEncode(user.Name) },
                        { "LoginUrl", WebUtility.HtmlEncode(loginUrl) }
                    })
                : _emailTemplateService.Render("AccountRejected.html", new()
                    {
                        { "Name", WebUtility.HtmlEncode(user.Name) },
                        { "RejectionReason", WebUtility.HtmlEncode(rejectionReason ?? "") }
                    });

            await _emailService.SendAsync(new EmailRequestDto
            {
                To = user.Email,
                Subject = subject,
                HtmlBody = body
            });

            return true;
        }
    }
}
