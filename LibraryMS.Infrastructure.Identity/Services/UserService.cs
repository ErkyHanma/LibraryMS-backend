using LibraryMS.Core.Application.Dtos.Base;
using LibraryMS.Core.Application.Dtos.Image;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Net;

namespace LibraryMS.Infrastructure.Identity.Services
{
    public class UserService : IUserService
    {
        private readonly UserManager<User> _userManager;
        private readonly ICloudinaryService _cloudinaryService;
        private readonly IBorrowRecordRepository _borrowRecordRepository;
        private readonly IdentityContext _identityContext;
        private readonly ISecurityAuditService _securityAuditService;

        public UserService(
            UserManager<User> userManager,
            ICloudinaryService cloudinaryService,
            IBorrowRecordRepository borrowRecordRepository,
            IdentityContext identityContext,
            ISecurityAuditService securityAuditService)
        {
            _userManager = userManager;
            _cloudinaryService = cloudinaryService;
            _borrowRecordRepository = borrowRecordRepository;
            _identityContext = identityContext;
            _securityAuditService = securityAuditService;
        }

        // Get all users with optional search, sorting, filtering and pagination
        public async Task<PaginatedResult<UserDto>> GetAllAsync(string? search, string? status, string? order = "asc", bool? isApproved = true, int page = 1, int limit = 10)
        {
            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var users = _userManager.Users;

            if (isApproved != null && isApproved == true)
                users = users.Where(u => u.EmailConfirmed && u.Status != UserStatus.Pending);


            // Search users by name, lastname, email or universityId
            if (!string.IsNullOrWhiteSpace(search))
            {
                users = users.Where(u =>
                    u.Name.ToLower().Contains(search.ToLower()) ||
                    u.LastName.ToLower().Contains(search.ToLower()) ||
                    u.Email!.ToLower().Contains(search.ToLower()) ||
                    u.UniversityId.ToLower().Contains(search.ToLower())
                );
            }


            // Get total count for pagination
            var total = await users.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);

            // Apply ordering
            users = order?.ToLower() == "asc"
               ? users.OrderBy(c => c.JoinedAt)
               : users.OrderByDescending(c => c.JoinedAt);


            var listUser = await users
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();

            List<UserDto> listUsersDtos = [];


            foreach (var user in listUser)
            {
                var roleString = (await _userManager.GetRolesAsync(user)).FirstOrDefault();
                if (!Enum.TryParse<Roles>(roleString, out var role))
                {
                    throw new Exception($"Invalid role '{roleString}'");
                }


                listUsersDtos.Add(new UserDto()
                {
                    Id = user.Id,
                    Name = user.Name,
                    LastName = user.LastName,
                    Email = user.Email ?? "",
                    ProfileImageUrl = user.ProfileImageUrl ?? "",
                    UniversityId = user.UniversityId,
                    Status = user.Status,
                    CreatedAt = user.CreatedAt,
                    JoinedAt = user.JoinedAt,
                    UpdatedAt = user.UpdatedAt,
                    Role = role,
                });
            }

            return new PaginatedResult<UserDto>
            {
                Data = listUsersDtos,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = totalPages
                }
            };
        }

        // Get all users with their borrowed record count. With optional search, sorting, filtering and pagination
        public async Task<PaginatedResult<UserListDto>> GetAllWithBorrowBookAsync(string? search, string? status, string? order = "asc", int page = 1, int limit = 10)
        {
            // Validate parameters
            if (page < 1) page = 1;
            if (limit < 1) limit = 10;
            if (limit > 100) limit = 100;

            var users = _userManager.Users;

            // only users who has been accepted
            users = users.Where(u => u.EmailConfirmed && u.Status != UserStatus.Pending);

            // Search users status
            if (!string.IsNullOrWhiteSpace(status))
            {
                Enum.TryParse<UserStatus>(status, true, out var result);
                users = users.Where(u => u.Status == result);
            }


            // Search users by name, lastname, email or universityId
            if (!string.IsNullOrWhiteSpace(search))
            {
                users = users.Where(u =>
                    u.Name.ToLower().Contains(search.ToLower()) ||
                    u.LastName.ToLower().Contains(search.ToLower()) ||
                    u.Email!.ToLower().Contains(search.ToLower()) ||
                    u.UniversityId.ToLower().Contains(search.ToLower())
                );
            }


            // Get total count for pagination
            var total = await users.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)limit);

            // Apply ordering
            users = order?.ToLower() == "asc"
               ? users.OrderBy(c => c.JoinedAt)
               : users.OrderByDescending(c => c.JoinedAt);


            var listUser = await users
                .Skip((page - 1) * limit)
                .Take(limit)
                .ToListAsync();

            List<UserListDto> listUsersDtos = [];

            foreach (var item in listUser)
            {
                var rolesList = await _userManager.GetRolesAsync(item);
                var roleString = rolesList.FirstOrDefault();

                if (!Enum.TryParse<Roles>(roleString, out var role))
                {
                    throw new Exception($"Invalid role '{roleString}'");
                }

                var borrowedBooksCount = await _borrowRecordRepository
                    .GetAllQuery().Where(br => br.UserId == item.Id).CountAsync();


                listUsersDtos.Add(new UserListDto()
                {
                    Id = item.Id,
                    Name = item.Name,
                    LastName = item.LastName,
                    Email = item.Email ?? "",
                    ProfileImageUrl = item.ProfileImageUrl ?? "",
                    UniversityId = item.UniversityId,
                    Status = item.Status,
                    CreatedAt = item.CreatedAt,
                    JoinedAt = item.JoinedAt,
                    UpdatedAt = item.UpdatedAt,
                    Role = role,
                    BorrowedBooksCount = borrowedBooksCount
                });
            }

            return new PaginatedResult<UserListDto>
            {
                Data = listUsersDtos,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = totalPages
                }
            };
        }

        public async Task<List<string>> GetUserIds(string? search)
        {
            var users = _userManager.Users;

            // Search users by name, lastname, email or universityId
            if (!string.IsNullOrWhiteSpace(search))
            {
                users = users.Where(u =>
                    u.Name.ToLower().Contains(search.ToLower()) ||
                    u.LastName.ToLower().Contains(search.ToLower())
                );
            }

            return await users.Select(u => u.Id).ToListAsync();
        }

        public async Task<List<string>> GetMemberUserIds(string? search)
        {
            var members = await _userManager.GetUsersInRoleAsync(Roles.User.ToString());
            var memberIds = members.Select(user => user.Id).ToArray();
            var users = _userManager.Users.Where(user => memberIds.Contains(user.Id));

            if (!string.IsNullOrWhiteSpace(search))
            {
                var normalizedSearch = search.ToLower();
                users = users.Where(user =>
                    user.Name.ToLower().Contains(normalizedSearch) ||
                    user.LastName.ToLower().Contains(normalizedSearch) ||
                    user.UniversityId.ToLower().Contains(normalizedSearch));
            }

            return await users.Select(user => user.Id).ToListAsync();
        }

        public async Task<PaginatedResult<CirculationMemberDto>> GetCirculationMembersAsync(
            string? search,
            int page = 1,
            int limit = 10)
        {
            if (page < 1)
                page = 1;

            if (limit < 1)
                limit = 10;

            if (limit > 100)
                limit = 100;

            var members = await _userManager.GetUsersInRoleAsync(Roles.User.ToString());
            var memberIds = members.Select(user => user.Id).ToArray();
            var users = _userManager.Users
                .Where(user => memberIds.Contains(user.Id))
                .Where(user => user.EmailConfirmed && user.Status == UserStatus.Approved);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var normalizedSearch = search.ToLower();
                users = users.Where(user =>
                    user.Name.ToLower().Contains(normalizedSearch) ||
                    user.LastName.ToLower().Contains(normalizedSearch) ||
                    user.UniversityId.ToLower().Contains(normalizedSearch));
            }

            var total = await users.CountAsync();
            var memberPage = await users
                .OrderBy(user => user.Name)
                .ThenBy(user => user.LastName)
                .Skip((page - 1) * limit)
                .Take(limit)
                .Select(user => new CirculationMemberDto
                {
                    Id = user.Id,
                    Name = user.Name,
                    LastName = user.LastName,
                    UniversityId = user.UniversityId
                })
                .ToListAsync();

            return new PaginatedResult<CirculationMemberDto>
            {
                Data = memberPage,
                Meta = new PageMetadata
                {
                    Page = page,
                    Limit = limit,
                    Total = total,
                    TotalPage = (int)Math.Ceiling(total / (double)limit)
                }
            };
        }

        public async Task<int> GetTotalUserCountAsync()
        {
            return await _userManager.Users.Where(u => u.Status != UserStatus.Pending).CountAsync();
        }

        public async Task<UserDto?> GetById(string Id)
        {
            var user = await _userManager.FindByIdAsync(Id);

            if (user == null)
            {
                return null;
            }

            var rolesList = await _userManager.GetRolesAsync(user);
            var roleString = rolesList.FirstOrDefault();

            if (!Enum.TryParse<Roles>(roleString, out var role))
            {
                throw new Exception($"Invalid role '{roleString}'");
            }

            var userDto = new UserDto()
            {
                Id = user.Id,
                Name = user.Name,
                LastName = user.LastName,
                Email = user.Email ?? "",
                ProfileImageUrl = user.ProfileImageUrl ?? "",
                UniversityId = user.UniversityId,
                Status = user.Status,
                CreatedAt = user.CreatedAt,
                JoinedAt = user.JoinedAt,
                UpdatedAt = user.UpdatedAt,
                Role = role,
            };


            return userDto;
        }

        public async Task<UserDto?> GetByEmail(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);

            if (user == null)
            {
                return null;
            }

            var rolesList = await _userManager.GetRolesAsync(user);
            var roleString = rolesList.FirstOrDefault();

            if (!Enum.TryParse<Roles>(roleString, out var role))
            {
                throw new Exception($"Invalid role '{roleString}'");
            }

            var userDto = new UserDto()
            {
                Id = user.Id,
                Name = user.Name,
                LastName = user.LastName,
                Email = user.Email ?? "",
                ProfileImageUrl = user.ProfileImageUrl ?? "",
                UniversityId = user.UniversityId,
                Status = user.Status,
                CreatedAt = user.CreatedAt,
                JoinedAt = user.JoinedAt,
                UpdatedAt = user.UpdatedAt,
                Role = role,
            };

            return userDto;
        }

        public async Task<UserProfileDto?> GetProfileById(string Id, string currentUserId, bool isAdmin)
        {
            if (!isAdmin && Id != currentUserId)
                throw ApiException.Forbidden("You are not allowed to view this profile.");

            var user = await _userManager.FindByIdAsync(Id);

            if (user == null)
                return null;

            var rolesList = await _userManager.GetRolesAsync(user);
            var roleString = rolesList.FirstOrDefault();

            if (!Enum.TryParse<Roles>(roleString, out var role))
            {
                throw new Exception($"Invalid role '{roleString}'");
            }

            var borrowedRecords = _borrowRecordRepository.GetAllQuery().Where(br => br.UserId == user.Id);

            var userDto = new UserProfileDto()
            {
                Id = user.Id,
                Name = user.Name,
                LastName = user.LastName,
                Email = user.Email ?? "",
                ProfileImageUrl = user.ProfileImageUrl ?? "",
                UniversityId = user.UniversityId,
                Status = user.Status,
                JoinedAt = user.JoinedAt,
                Role = role,
                TotalBorrowed = await borrowedRecords.CountAsync(),
                CurrentlyActive = await borrowedRecords.Where(br => br.ReturnDate == null).CountAsync(),
                OverdueBooks = await borrowedRecords
                    .Where(br => br.ReturnDate == null && br.DueDate < DateTime.UtcNow).CountAsync(),
                MaxAllowedBooks = 5
            };


            return userDto;
        }

        public async Task<bool> ChangeRole(string id, Roles role, string actorUserId)
        {
            if (id == actorUserId)
                throw ApiException.Forbidden("You cannot change your own role.");

            if (role == Roles.Demo)
                throw ApiException.BadRequest("The demo role cannot be assigned to an account.");

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return false;

            if (await HasUnacceptedStaffInvitationAsync(id))
                throw ApiException.Conflict("This account has an unaccepted staff invitation.");

            var currentRoles = await _userManager.GetRolesAsync(user);
            if (currentRoles.Contains(role.ToString(), StringComparer.OrdinalIgnoreCase))
                return true;

            var currentRole = currentRoles.FirstOrDefault();
            if (currentRole == Roles.Demo.ToString())
                throw ApiException.Forbidden("The demo account role cannot be changed.");

            if (role != Roles.User)
            {
                if (user.Status != UserStatus.Approved)
                    throw ApiException.Forbidden("Only approved accounts can be promoted to a staff role.");

                if (!user.EmailConfirmed)
                    throw ApiException.Forbidden("Only email-confirmed accounts can be promoted to a staff role.");
            }

            if (role == Roles.Librarian && currentRole != Roles.User.ToString())
                throw ApiException.Forbidden("Only active library members can be promoted to Librarian.");

            await using var transaction = await BeginTransactionIfRelationalAsync();
            if (currentRole == Roles.Admin.ToString())
            {
                if (role != Roles.Admin)
                {
                    var isActiveAdmin = user.Status == UserStatus.Approved && user.EmailConfirmed;
                    if (isActiveAdmin)
                    {
                        var activeAdminCount = await GetActiveAdminCountAsync();
                        if (activeAdminCount <= 1)
                            throw ApiException.Conflict("The last Admin cannot be demoted.");
                    }
                }
            }

            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
                throw ApiException.InternalServerError("The existing role could not be removed.");

            var result = await _userManager.AddToRoleAsync(user, role.ToString());
            if (!result.Succeeded)
                throw ApiException.InternalServerError("The new role could not be assigned.");

            await _identityContext.RefreshTokens
                .Where(refreshToken => refreshToken.UserId == user.Id)
                .ExecuteDeleteAsync();
            await _securityAuditService.RecordAsync(
                actorUserId,
                user.Id,
                $"RoleChanged:{currentRole}->{role}");

            if (transaction != null)
                await transaction.CommitAsync();

            return true;
        }

        public async Task<bool> ChangeStatus(string id, UserStatus status, string actorUserId)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return false;

            if (await HasUnacceptedStaffInvitationAsync(id))
                throw ApiException.Conflict("This account has an unaccepted staff invitation.");

            await using var transaction = await BeginTransactionIfRelationalAsync();
            var userRoles = await _userManager.GetRolesAsync(user);
            if (status == UserStatus.Blocked)
            {
                if (userRoles.Contains(Roles.Admin.ToString()))
                {
                    var activeAdminCount = await GetActiveAdminCountAsync();
                    if (activeAdminCount <= 1)
                        throw ApiException.Conflict("The last Admin cannot be blocked.");
                }
            }

            var previousStatus = user.Status;
            switch (status)
            {
                case UserStatus.Approved:
                    user.Status = UserStatus.Approved;
                    user.LockoutEnabled = false;
                    user.LockoutEnd = null;

                    if (user.JoinedAt == null)
                        user.JoinedAt = DateTime.UtcNow;
                    break;

                case UserStatus.Blocked:
                    user.Status = UserStatus.Blocked;
                    user.LockoutEnabled = true;
                    user.LockoutEnd = DateTimeOffset.MaxValue;
                    break;
                default:
                    return false;
            }

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return false;

            if (status == UserStatus.Blocked)
            {
                await _identityContext.RefreshTokens
                    .Where(refreshToken => refreshToken.UserId == user.Id)
                    .ExecuteDeleteAsync();
            }

            await _securityAuditService.RecordAsync(
                actorUserId,
                user.Id,
                $"StatusChanged:{previousStatus}->{status}");

            if (transaction != null)
                await transaction.CommitAsync();

            return true;
        }

        public async Task<UserDto> EditUserAsync(string id, EditUserDto dto, string currentUserId, bool isAdmin)
        {
            if (!isAdmin && id != currentUserId)
                throw ApiException.Forbidden("You are not allowed to edit this profile.");

            ImageUploadResultDto? newImage = null;
            var existingProfileImageKey = string.Empty;

            try
            {
                var user = await _userManager.FindByIdAsync(id);

                if (user == null)
                    throw ApiException.NotFound($"User with ID {id} not found!");

                var roleList = await _userManager.GetRolesAsync(user);


                if (dto.ProfileImageFile != null)
                {
                    newImage = await _cloudinaryService.UploadImageAsync(dto.ProfileImageFile, "LibraryMS/Users");
                    existingProfileImageKey = user.ProfileImageKey ?? string.Empty;
                }

                user.Name = dto.Name;
                user.LastName = dto.LastName;
                user.ProfileImageUrl = newImage?.FileImageUrl ?? user.ProfileImageUrl;
                user.ProfileImageKey = newImage?.FileImageKey ?? user.ProfileImageKey;

                var result = await _userManager.UpdateAsync(user);

                // Rollback: Delete the newly uploaded image if user update fails
                if (!result.Succeeded && newImage != null)
                    await _cloudinaryService.DeleteImageAsync(newImage.FileImageKey);


                // If new image is uploaded delete old image from cloudinary
                if (!string.IsNullOrEmpty(existingProfileImageKey) && newImage != null)
                {
                    await _cloudinaryService.DeleteImageAsync(existingProfileImageKey);
                }

                return new UserDto()
                {
                    Id = user.Id,
                    Name = user.Name,
                    LastName = user.LastName,
                    Email = user.Email ?? "",
                    ProfileImageUrl = user.ProfileImageUrl ?? "",
                    UniversityId = user.UniversityId,
                    Status = user.Status,
                    CreatedAt = user.CreatedAt,
                    JoinedAt = user.JoinedAt,
                    UpdatedAt = user.UpdatedAt,
                    Role = Enum.Parse<Roles>(roleList.FirstOrDefault() ?? Roles.User.ToString()),
                };

            }
            catch (Exception)
            {
                if (newImage != null)
                    // Rollback: Delete the newly uploaded image if user update fails
                    await _cloudinaryService.DeleteImageAsync(newImage.FileImageKey);

                throw;
            }
        }

        public async Task DeleteAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                throw new ApiException($"There is no account registered with this user ID: {id}", (int)HttpStatusCode.NotFound);

            await _userManager.DeleteAsync(user);
        }

        private async Task<IDbContextTransaction?> BeginTransactionIfRelationalAsync()
        {
            if (!_identityContext.Database.IsRelational())
                return null;

            return await _identityContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        }

        private async Task<int> GetActiveAdminCountAsync()
        {
            var administrators = await _userManager.GetUsersInRoleAsync(Roles.Admin.ToString());
            return administrators.Count(user =>
                user.EmailConfirmed && user.Status == UserStatus.Approved);
        }

        private Task<bool> HasUnacceptedStaffInvitationAsync(string userId)
        {
            return _identityContext.StaffInvitations
                .AnyAsync(invitation => invitation.UserId == userId && invitation.AcceptedAtUtc == null);
        }

    }
}
