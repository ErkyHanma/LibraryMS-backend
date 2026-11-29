using FluentAssertions;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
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
        private readonly Mock<UserManager<User>> _userManagerMock;
        private readonly Mock<ICloudinaryService> _cloudinaryServiceMock;

        public UserServiceTest()
        {
            _dbContextOptions = new DbContextOptionsBuilder<LibraryMSContext>()
                .UseInMemoryDatabase($"LibraryMSUserTestDB_{Guid.NewGuid()}")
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
        }

        public UserService CreateService()
        {
            var context = new LibraryMSContext(_dbContextOptions);
            var borrowRecordRepository = new BorrowRecordRepository(context);

            return new UserService(_userManagerMock.Object, _cloudinaryServiceMock.Object, borrowRecordRepository);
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
    }
}
