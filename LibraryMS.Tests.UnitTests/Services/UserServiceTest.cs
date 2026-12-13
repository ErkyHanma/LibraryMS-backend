using FluentAssertions;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Services;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Net;

namespace LibraryMS.Tests.UnitTests.Services
{
    public class UserServiceTest
    {
        private readonly DbContextOptions<LibraryMSContext> _dbContextOptions;
        private readonly DbContextOptions<IdentityContext> _identityContextOptions;
        private readonly Mock<UserManager<User>> _userManagerMock;
        private readonly Mock<ICloudinaryService> _cloudinaryServiceMock;
        private readonly Mock<ISecurityAuditService> _securityAuditServiceMock;

        public UserServiceTest()
        {
            _dbContextOptions = new DbContextOptionsBuilder<LibraryMSContext>()
                .UseInMemoryDatabase($"LibraryMSUserTestDB_{Guid.NewGuid()}")
                .Options;
            _identityContextOptions = new DbContextOptionsBuilder<IdentityContext>()
                .UseInMemoryDatabase($"LibraryMSIdentityUserTestDB_{Guid.NewGuid()}")
                .Options;

            _userManagerMock = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                Mock.Of<IOptions<IdentityOptions>>(),
                Mock.Of<IPasswordHasher<User>>(),
                Array.Empty<IUserValidator<User>>(),
                Array.Empty<IPasswordValidator<User>>(),
                Mock.Of<ILookupNormalizer>(),
                Mock.Of<IdentityErrorDescriber>(),
                Mock.Of<IServiceProvider>(),
                Mock.Of<ILogger<UserManager<User>>>());

            _cloudinaryServiceMock = new Mock<ICloudinaryService>();
            _securityAuditServiceMock = new Mock<ISecurityAuditService>();
        }

        public UserService CreateService()
        {
            var context = new LibraryMSContext(_dbContextOptions);
            var borrowRecordRepository = new BorrowRecordRepository(context);
            var identityContext = new IdentityContext(_identityContextOptions);

            return new UserService(
                _userManagerMock.Object,
                _cloudinaryServiceMock.Object,
                borrowRecordRepository,
                identityContext,
                _securityAuditServiceMock.Object);
        }

        private static User CreateUser(string id, string name = "Test", string lastName = "User")
        {
            return new User
            {
                Id = id,
                Name = name,
                LastName = lastName,
                UniversityId = $"uni-{id}",
                Email = $"{id}@example.com",
                UserName = id,
                Status = UserStatus.Approved,
            };
        }

        private static EditUserDto CreateEditDto(string name = "Changed", string lastName = "Name")
        {
            return new EditUserDto
            {
                Name = name,
                LastName = lastName,
            };
        }

        private void SetupUser(string id, IdentityResult? updateResult = null)
        {
            var user = CreateUser(id);

            _userManagerMock
                .Setup(m => m.FindByIdAsync(id))
                .ReturnsAsync(user);

            _userManagerMock
                .Setup(m => m.GetRolesAsync(user))
                .ReturnsAsync(new List<string> { nameof(Roles.User) });

            if (updateResult != null)
                _userManagerMock
                    .Setup(m => m.UpdateAsync(user))
                    .ReturnsAsync(updateResult);
        }

        [Fact]
        public async Task GetProfileById_Should_Forbid_Another_Users_Profile()
        {
            var service = CreateService();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.GetProfileById("user-2", "user-1", false));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task GetProfileById_Should_Return_Own_Profile()
        {
            var service = CreateService();
            SetupUser("user-1");

            var result = await service.GetProfileById("user-1", "user-1", false);

            result.Should().NotBeNull();
            result!.Id.Should().Be("user-1");
            result.Role.Should().Be(Roles.User);
            result.MaxAllowedBooks.Should().Be(5);
        }

        [Fact]
        public async Task GetProfileById_Should_Allow_Admin_To_Read_Another_Users_Profile()
        {
            var service = CreateService();
            SetupUser("user-2");

            var result = await service.GetProfileById("user-2", "admin-1", true);

            result.Should().NotBeNull();
            result!.Id.Should().Be("user-2");
        }

        [Fact]
        public async Task GetProfileById_Should_Return_Null_When_Own_Profile_Missing()
        {
            var service = CreateService();
            _userManagerMock
                .Setup(m => m.FindByIdAsync("user-1"))
                .ReturnsAsync((User?)null);

            var result = await service.GetProfileById("user-1", "user-1", false);

            result.Should().BeNull();
        }

        [Fact]
        public async Task EditUserAsync_Should_Forbid_Another_Users_Profile()
        {
            var service = CreateService();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.EditUserAsync("user-2", CreateEditDto(), "user-1", false));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
            _userManagerMock.Verify(m => m.UpdateAsync(It.IsAny<User>()), Times.Never);
            _cloudinaryServiceMock.Verify(
                c => c.UploadImageAsync(It.IsAny<IFormFile>(), It.IsAny<string>()),
                Times.Never);
        }

        [Fact]
        public async Task EditUserAsync_Should_Update_Own_Profile()
        {
            var service = CreateService();
            SetupUser("user-1", IdentityResult.Success);

            var result = await service.EditUserAsync("user-1", CreateEditDto("New", "Name"), "user-1", false);

            result.Name.Should().Be("New");
            result.LastName.Should().Be("Name");
        }

        [Fact]
        public async Task EditUserAsync_Should_Allow_Admin_To_Edit_Another_Users_Profile()
        {
            var service = CreateService();
            SetupUser("user-2", IdentityResult.Success);

            var result = await service.EditUserAsync("user-2", CreateEditDto(), "admin-1", true);

            result.Id.Should().Be("user-2");
        }

        [Fact]
        public async Task EditUserAsync_Should_Throw_NotFound_When_User_Missing()
        {
            var service = CreateService();
            _userManagerMock
                .Setup(m => m.FindByIdAsync("user-1"))
                .ReturnsAsync((User?)null);

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.EditUserAsync("user-1", CreateEditDto(), "user-1", false));

            exception.StatusCode.Should().Be((int)HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task ChangeRole_Should_Forbid_Changing_Your_Own_Role()
        {
            var service = CreateService();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.ChangeRole("admin-1", Roles.Librarian, "admin-1"));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
            _userManagerMock.Verify(manager => manager.FindByIdAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRole_Should_Protect_The_Last_Admin()
        {
            var service = CreateService();
            var administrator = CreateUser("admin-1");
            administrator.EmailConfirmed = true;

            _userManagerMock
                .Setup(manager => manager.FindByIdAsync(administrator.Id))
                .ReturnsAsync(administrator);
            _userManagerMock
                .Setup(manager => manager.GetRolesAsync(administrator))
                .ReturnsAsync(new List<string> { Roles.Admin.ToString() });
            _userManagerMock
                .Setup(manager => manager.GetUsersInRoleAsync(Roles.Admin.ToString()))
                .ReturnsAsync(new List<User> { administrator });

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.ChangeRole("admin-1", Roles.User, "admin-2"));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Conflict);
            _userManagerMock.Verify(
                manager => manager.RemoveFromRolesAsync(It.IsAny<User>(), It.IsAny<IEnumerable<string>>()),
                Times.Never);
        }

        [Fact]
        public async Task GetCirculationMembersAsync_Should_Return_Only_Approved_Members_With_Basic_Fields()
        {
            var service = CreateService();
            var approvedMember = CreateUser("member-1", "Mina", "Member");
            approvedMember.EmailConfirmed = true;
            var blockedMember = CreateUser("member-2", "Bora", "Blocked");
            blockedMember.EmailConfirmed = true;
            blockedMember.Status = UserStatus.Blocked;
            var librarian = CreateUser("staff-1", "Lina", "Librarian");
            librarian.EmailConfirmed = true;

            await using var identityContext = new IdentityContext(_identityContextOptions);
            identityContext.Users.AddRange(approvedMember, blockedMember, librarian);
            await identityContext.SaveChangesAsync();

            _userManagerMock.Setup(manager => manager.Users).Returns(identityContext.Users);
            _userManagerMock
                .Setup(manager => manager.GetUsersInRoleAsync(Roles.User.ToString()))
                .ReturnsAsync(new List<User> { approvedMember, blockedMember });

            var result = await service.GetCirculationMembersAsync("Mina");

            result.Data.Should().ContainSingle();
            result.Data[0].Id.Should().Be(approvedMember.Id);
            result.Data[0].UniversityId.Should().Be(approvedMember.UniversityId);
        }
    }
}
