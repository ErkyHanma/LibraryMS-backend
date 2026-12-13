using LibraryMS.Core.Application.Dtos.Email;
using LibraryMS.Core.Application.Dtos.StaffInvitation;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;
using System.Net;

namespace LibraryMS.Infrastructure.Identity.Services
{
    public class StaffInvitationService : IStaffInvitationService
    {
        private static readonly TimeSpan InvitationLifetime = TimeSpan.FromHours(72);

        private readonly IdentityContext _context;
        private readonly UserManager<User> _userManager;
        private readonly IEmailService _emailService;
        private readonly IEmailTemplateService _emailTemplateService;
        private readonly IValidationService _validationService;
        private readonly ISecurityAuditService _securityAuditService;
        private readonly string _frontendUrl;

        public StaffInvitationService(
            IdentityContext context,
            UserManager<User> userManager,
            IEmailService emailService,
            IEmailTemplateService emailTemplateService,
            IValidationService validationService,
            ISecurityAuditService securityAuditService,
            IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _emailService = emailService;
            _emailTemplateService = emailTemplateService;
            _validationService = validationService;
            _securityAuditService = securityAuditService;
            _frontendUrl = configuration.GetValue<string>("Frontend:Url")?.TrimEnd('/')
                ?? throw new ArgumentException("Frontend:Url is missing.");
        }

        public async Task<StaffInvitationDto> CreateAsync(CreateStaffInvitationDto dto, string actorUserId)
        {
            await _validationService.ValidateAsync(dto);

            var email = dto.Email.Trim();
            var universityId = dto.UniversityId.Trim();

            if (await _userManager.FindByEmailAsync(email) != null)
                throw ApiException.Conflict("An account with this email already exists. Promote the existing approved member instead.");

            var universityIdExists = await _userManager.Users
                .AnyAsync(user => user.UniversityId == universityId);

            if (universityIdExists)
                throw ApiException.Conflict("An account with this university ID already exists.");

            var now = DateTime.UtcNow;
            var invitationToken = CreateToken();
            await using var transaction = await BeginTransactionIfRelationalAsync();
            var user = new User
            {
                Name = dto.Name.Trim(),
                LastName = dto.LastName.Trim(),
                Email = email,
                UserName = email,
                UniversityId = universityId,
                Status = UserStatus.Pending,
                EmailConfirmed = false,
                CreatedAt = now
            };

            var temporaryPassword = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48)) + "aA1!";
            var createResult = await _userManager.CreateAsync(user, temporaryPassword);

            if (!createResult.Succeeded)
                throw ApiException.BadRequest(string.Join(", ", createResult.Errors.Select(error => error.Description)));

            var invitation = new StaffInvitation
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                InvitedByUserId = actorUserId,
                TokenHash = HashToken(invitationToken),
                CreatedAtUtc = now,
                LastSentAtUtc = now,
                ExpiresAtUtc = now.Add(InvitationLifetime),
                User = user
            };

            _context.StaffInvitations.Add(invitation);
            await _context.SaveChangesAsync();
            await _securityAuditService.RecordAsync(actorUserId, user.Id, "StaffInvitationCreated");
            if (transaction != null)
                await transaction.CommitAsync();

            await SendInvitationAsync(invitation, invitationToken);

            return MapInvitation(invitation, now);
        }

        public async Task<List<StaffInvitationDto>> GetAllAsync()
        {
            var now = DateTime.UtcNow;
            var invitations = await _context.StaffInvitations
                .Include(invitation => invitation.User)
                .OrderByDescending(invitation => invitation.CreatedAtUtc)
                .ToListAsync();

            return invitations
                .Select(invitation => MapInvitation(invitation, now))
                .ToList();
        }

        public async Task<StaffInvitationDto> ResendAsync(Guid invitationId, string actorUserId)
        {
            var invitation = await _context.StaffInvitations
                .Include(currentInvitation => currentInvitation.User)
                .FirstOrDefaultAsync(currentInvitation => currentInvitation.Id == invitationId)
                ?? throw ApiException.NotFound("Staff invitation not found.");

            if (invitation.AcceptedAtUtc != null)
                throw ApiException.Conflict("This invitation cannot be resent.");

            var roles = await _userManager.GetRolesAsync(invitation.User!);
            if (roles.Count > 0)
                throw ApiException.Conflict("This account already has an assigned role.");

            var token = CreateToken();
            var now = DateTime.UtcNow;
            await using var transaction = await BeginTransactionIfRelationalAsync();
            invitation.TokenHash = HashToken(token);
            invitation.LastSentAtUtc = now;
            invitation.ExpiresAtUtc = now.Add(InvitationLifetime);
            invitation.RevokedAtUtc = null;

            await _context.SaveChangesAsync();
            await _securityAuditService.RecordAsync(actorUserId, invitation.UserId, "StaffInvitationResent");
            if (transaction != null)
                await transaction.CommitAsync();

            await SendInvitationAsync(invitation, token);

            return MapInvitation(invitation, now);
        }

        public async Task RevokeAsync(Guid invitationId, string actorUserId)
        {
            var invitation = await _context.StaffInvitations
                .FirstOrDefaultAsync(currentInvitation => currentInvitation.Id == invitationId)
                ?? throw ApiException.NotFound("Staff invitation not found.");

            if (invitation.AcceptedAtUtc != null)
                throw ApiException.Conflict("This invitation cannot be revoked.");

            if (invitation.RevokedAtUtc != null)
                throw ApiException.Conflict("This invitation cannot be revoked.");

            await using var transaction = await BeginTransactionIfRelationalAsync();
            invitation.RevokedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await _securityAuditService.RecordAsync(actorUserId, invitation.UserId, "StaffInvitationRevoked");
            if (transaction != null)
                await transaction.CommitAsync();
        }

        public async Task AcceptAsync(AcceptStaffInvitationDto dto)
        {
            await _validationService.ValidateAsync(dto);

            var tokenHash = HashToken(dto.Token);
            var invitation = await _context.StaffInvitations
                .Include(currentInvitation => currentInvitation.User)
                .FirstOrDefaultAsync(currentInvitation => currentInvitation.TokenHash == tokenHash)
                ?? throw ApiException.BadRequest("This invitation is invalid or has expired.");

            if (invitation.AcceptedAtUtc != null)
                throw ApiException.BadRequest("This invitation is invalid or has expired.");

            if (invitation.RevokedAtUtc != null)
                throw ApiException.BadRequest("This invitation is invalid or has expired.");

            if (invitation.ExpiresAtUtc <= DateTime.UtcNow)
                throw ApiException.BadRequest("This invitation is invalid or has expired.");

            var user = invitation.User
                ?? throw ApiException.NotFound("The invited account was not found.");
            var currentRoles = await _userManager.GetRolesAsync(user);

            if (currentRoles.Count > 0)
                throw ApiException.Conflict("This account already has an assigned role.");

            await using var transaction = await BeginTransactionIfRelationalAsync();
            var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var passwordResult = await _userManager.ResetPasswordAsync(user, identityToken, dto.Password);

            if (!passwordResult.Succeeded)
                throw ApiException.BadRequest(string.Join(", ", passwordResult.Errors.Select(error => error.Description)));

            user.EmailConfirmed = true;
            user.Status = UserStatus.Approved;
            user.JoinedAt = DateTime.UtcNow;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
                throw ApiException.InternalServerError("The staff account could not be activated.");

            var roleResult = await _userManager.AddToRoleAsync(user, Roles.Librarian.ToString());
            if (!roleResult.Succeeded)
                throw ApiException.InternalServerError("The staff role could not be assigned.");

            invitation.AcceptedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await _securityAuditService.RecordAsync(user.Id, user.Id, "StaffInvitationAccepted");
            if (transaction != null)
                await transaction.CommitAsync();
        }

        private async Task SendInvitationAsync(StaffInvitation invitation, string token)
        {
            var user = invitation.User
                ?? await _userManager.FindByIdAsync(invitation.UserId)
                ?? throw ApiException.NotFound("The invited account was not found.");
            var setupUrl = $"{_frontendUrl}/auth/accept-staff-invitation#token={Uri.EscapeDataString(token)}";
            var body = _emailTemplateService.Render("StaffInvitation.html", new()
            {
                ["Name"] = WebUtility.HtmlEncode(user.Name),
                ["SetupUrl"] = WebUtility.HtmlEncode(setupUrl),
                ["ExpiresAt"] = invitation.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm 'UTC'")
            });

            await _emailService.SendAsync(new EmailRequestDto
            {
                To = user.Email,
                Subject = "Set up your LibraryMS staff account",
                HtmlBody = body
            });
        }

        private static string CreateToken()
        {
            return WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        }

        private static string HashToken(string token)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        private static StaffInvitationDto MapInvitation(StaffInvitation invitation, DateTime now)
        {
            var status = "Pending";

            if (invitation.AcceptedAtUtc != null)
                status = "Accepted";
            else if (invitation.RevokedAtUtc != null)
                status = "Revoked";
            else if (invitation.ExpiresAtUtc <= now)
                status = "Expired";

            return new StaffInvitationDto
            {
                Id = invitation.Id,
                Name = invitation.User?.Name ?? string.Empty,
                LastName = invitation.User?.LastName ?? string.Empty,
                Email = invitation.User?.Email ?? string.Empty,
                UniversityId = invitation.User?.UniversityId ?? string.Empty,
                CreatedAtUtc = invitation.CreatedAtUtc,
                ExpiresAtUtc = invitation.ExpiresAtUtc,
                AcceptedAtUtc = invitation.AcceptedAtUtc,
                RevokedAtUtc = invitation.RevokedAtUtc,
                Status = status
            };
        }

        private async Task<IDbContextTransaction?> BeginTransactionIfRelationalAsync()
        {
            if (!_context.Database.IsRelational())
                return null;

            return await _context.Database.BeginTransactionAsync();
        }
    }
}
