using FluentAssertions;
using LibraryMS.Core.Application.Dtos.Email;
using LibraryMS.Core.Application.Dtos.StaffInvitation;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using LibraryMS.Infrastructure.Identity.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Cryptography;
using System.Text;

namespace LibraryMS.Tests.UnitTests.Services
{
    public class StaffInvitationServiceTest
    {
        [Fact]
        public async Task CreateAsync_Should_Save_Only_A_Hash_And_Email_A_Setup_Link()
        {
            var options = new DbContextOptionsBuilder<IdentityContext>()
                .UseInMemoryDatabase($"StaffInvitationCreate_{Guid.NewGuid()}")
                .Options;

            await using var context = new IdentityContext(options);
            var userManager = CreateUserManager(context);
            string? invitationUrl = null;
            EmailRequestDto? sentEmail = null;
            var emailTemplate = new Mock<IEmailTemplateService>();
            emailTemplate
                .Setup(template => template.Render("StaffInvitation.html", It.IsAny<Dictionary<string, string>>()))
                .Returns((string _, Dictionary<string, string> values) =>
                {
                    invitationUrl = values["SetupUrl"];
                    return "invitation email";
                });

            var service = CreateService(
                context,
                userManager,
                emailTemplate,
                emailRequest => sentEmail = emailRequest);

            var result = await service.CreateAsync(new CreateStaffInvitationDto
            {
                Name = "Lina",
                LastName = "Librarian",
                Email = "lina@example.com",
                UniversityId = "STAFF-001"
            }, "admin-1");

            var storedInvitation = await context.StaffInvitations.SingleAsync();
            result.Status.Should().Be("Pending");
            result.ExpiresAtUtc.Should().BeCloseTo(DateTime.UtcNow.AddHours(72), TimeSpan.FromSeconds(5));
            storedInvitation.TokenHash.Should().HaveLength(64);
            invitationUrl.Should().Contain("/auth/accept-staff-invitation#token=");
            sentEmail.Should().NotBeNull();
            sentEmail!.To.Should().Be("lina@example.com");
        }

        [Fact]
        public async Task AcceptAsync_Should_Activate_An_Invitation_Only_Once()
        {
            const string inviteToken = "one-time-token";
            var options = new DbContextOptionsBuilder<IdentityContext>()
                .UseInMemoryDatabase($"StaffInvitationAccept_{Guid.NewGuid()}")
                .Options;

            await using var context = new IdentityContext(options);
            var user = new User
            {
                Id = "invited-user",
                Name = "Lina",
                LastName = "Librarian",
                Email = "lina@example.com",
                UserName = "lina@example.com",
                UniversityId = "STAFF-001",
                EmailConfirmed = false,
                Status = UserStatus.Pending
            };
            var invitation = new StaffInvitation
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                InvitedByUserId = "admin-1",
                TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(inviteToken))),
                CreatedAtUtc = DateTime.UtcNow,
                LastSentAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(72),
                User = user
            };

            context.StaffInvitations.Add(invitation);
            await context.SaveChangesAsync();

            var userManager = CreateUserManager(context);
            userManager
                .Setup(manager => manager.GetRolesAsync(user))
                .ReturnsAsync(new List<string>());
            userManager
                .Setup(manager => manager.GeneratePasswordResetTokenAsync(user))
                .ReturnsAsync("identity-reset-token");
            userManager
                .Setup(manager => manager.ResetPasswordAsync(user, "identity-reset-token", "GoodPassword1!"))
                .ReturnsAsync(IdentityResult.Success);
            userManager
                .Setup(manager => manager.UpdateAsync(user))
                .ReturnsAsync(IdentityResult.Success);
            userManager
                .Setup(manager => manager.AddToRoleAsync(user, Roles.Librarian.ToString()))
                .ReturnsAsync(IdentityResult.Success);

            var auditService = new Mock<ISecurityAuditService>();
            auditService
                .Setup(audit => audit.RecordAsync(user.Id, user.Id, "StaffInvitationAccepted", "Succeeded"))
                .Returns(Task.CompletedTask);
            var service = CreateService(context, userManager, auditService: auditService);
            var dto = new AcceptStaffInvitationDto
            {
                Token = inviteToken,
                Password = "GoodPassword1!",
                ConfirmPassword = "GoodPassword1!"
            };

            await service.AcceptAsync(dto);

            user.Status.Should().Be(UserStatus.Approved);
            user.EmailConfirmed.Should().BeTrue();
            invitation.AcceptedAtUtc.Should().NotBeNull();
            userManager.Verify(
                manager => manager.AddToRoleAsync(user, Roles.Librarian.ToString()),
                Times.Once);

            var exception = await Assert.ThrowsAsync<ApiException>(() => service.AcceptAsync(dto));
            exception.StatusCode.Should().Be(400);
        }

        private static StaffInvitationService CreateService(
            IdentityContext context,
            Mock<UserManager<User>> userManager,
            Mock<IEmailTemplateService>? emailTemplate = null,
            Action<EmailRequestDto>? captureEmail = null,
            Mock<ISecurityAuditService>? auditService = null)
        {
            var emailService = new Mock<IEmailService>();
            emailService
                .Setup(service => service.SendAsync(It.IsAny<EmailRequestDto>()))
                .Callback<EmailRequestDto>(emailRequest => captureEmail?.Invoke(emailRequest))
                .Returns(Task.CompletedTask);

            var validationService = new Mock<IValidationService>();
            validationService
                .Setup(service => service.ValidateAsync(It.IsAny<CreateStaffInvitationDto>()))
                .Returns(Task.CompletedTask);
            validationService
                .Setup(service => service.ValidateAsync(It.IsAny<AcceptStaffInvitationDto>()))
                .Returns(Task.CompletedTask);

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Frontend:Url"] = "https://library.example.com"
                })
                .Build();

            var actualAuditService = auditService ?? new Mock<ISecurityAuditService>();
            actualAuditService
                .Setup(service => service.RecordAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            return new StaffInvitationService(
                context,
                userManager.Object,
                emailService.Object,
                (emailTemplate ?? new Mock<IEmailTemplateService>()).Object,
                validationService.Object,
                actualAuditService.Object,
                configuration);
        }

        private static Mock<UserManager<User>> CreateUserManager(IdentityContext context)
        {
            var userManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                Options.Create(new IdentityOptions()),
                new PasswordHasher<User>(),
                Array.Empty<IUserValidator<User>>(),
                Array.Empty<IPasswordValidator<User>>(),
                Mock.Of<ILookupNormalizer>(),
                Mock.Of<IdentityErrorDescriber>(),
                Mock.Of<IServiceProvider>(),
                Mock.Of<ILogger<UserManager<User>>>());

            userManager.Setup(manager => manager.Users).Returns(context.Users);
            userManager.Setup(manager => manager.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync((User?)null);
            userManager
                .Setup(manager => manager.CreateAsync(It.IsAny<User>(), It.IsAny<string>()))
                .Callback<User, string>((user, _) => user.Id = "invited-user")
                .ReturnsAsync(IdentityResult.Success);

            return userManager;
        }
    }
}
