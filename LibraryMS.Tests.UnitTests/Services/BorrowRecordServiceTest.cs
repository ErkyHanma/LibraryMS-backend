using AutoMapper;
using FluentAssertions;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Application.Mappings;
using LibraryMS.Core.Application.Services;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Settings;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Net;

namespace LibraryMS.Tests.UnitTests.Services
{
    public class BorrowRecordServiceTest
    {
        private readonly DbContextOptions<LibraryMSContext> _dbContextOptions;
        private readonly Mock<IValidationService> _validationServiceMock;
        private readonly Mock<IUserService> _userServiceMock;
        private readonly Mock<IBorrowingNotificationService> _borrowingNotificationServiceMock;
        private readonly IMapper _mapper;

        public BorrowRecordServiceTest()
        {
            _dbContextOptions = new DbContextOptionsBuilder<LibraryMSContext>()
                .UseInMemoryDatabase($"LibraryMSTestDB_{Guid.NewGuid()}")
                .Options;

            var config = new MapperConfiguration(cfg =>
            {
                cfg.AddProfile<BookMappingProfile>();
                cfg.AddProfile<BorrowRecordMappingProfile>();
                cfg.AddProfile<CategoryMappingProfile>();
            });

            _mapper = config.CreateMapper();
            _validationServiceMock = new Mock<IValidationService>();
            _userServiceMock = new Mock<IUserService>();
            _borrowingNotificationServiceMock = new Mock<IBorrowingNotificationService>();
        }

        public BorrowRecordService CreateService(LoanPolicy? loanPolicy = null)
        {
            var policy = loanPolicy ?? new LoanPolicy();
            var context = new LibraryMSContext(_dbContextOptions);
            var borrowRecordRepo = new BorrowRecordRepository(context);
            var borrowingRequestRepo = new BorrowingRequestRepository(context, new BookRepository(context));
            var expiryService = new BorrowingRequestExpiryService(
                borrowingRequestRepo,
                _userServiceMock.Object,
                _borrowingNotificationServiceMock.Object,
                NullLogger<BorrowingRequestExpiryService>.Instance);
            var checkoutEligibility = new CheckoutEligibilityService(
                _userServiceMock.Object,
                borrowRecordRepo,
                borrowingRequestRepo,
                expiryService,
                Options.Create(policy));

            return new BorrowRecordService(
                borrowRecordRepo,
                _userServiceMock.Object,
                _validationServiceMock.Object,
                checkoutEligibility,
                _borrowingNotificationServiceMock.Object,
                _mapper,
                Options.Create(policy)
            );
        }

        private static UserDto CreateUserDto(
            string id = "user-1",
            string universityId = "",
            UserStatus status = UserStatus.Approved)
        {
            return new UserDto
            {
                Id = id,
                Name = "Test",
                LastName = "User",
                Email = "",
                ProfileImageUrl = "",
                Role = Roles.User,
                UniversityId = universityId,
                Status = status,
            };
        }

        private static Book CreateBook(int? Id = 0, string title = "Test Title", string author = "Test Author")
        {
            return new Book
            {
                BookId = Id ?? 0,
                Title = title,
                Author = author,
                Description = "Description",
                Summary = "Summary",
                Pages = 100,
                PublishDate = DateTime.UtcNow,
                CoverImageUrl = "url",
                CoverImageKey = "key",
                TotalCopies = 10,
                AvailableCopies = 10
            };
        }


        private static BorrowRecord CreateBorrowRecord(
            int id = 1,
            string userId = "user-1",
            int bookId = 1,
            DateTime? returnDate = null,
            DateTime? dueDate = null)
        {
            return new BorrowRecord
            {
                BorrowRecordId = id,
                ReceiptId = $"receipt-{id}",
                UserId = userId,
                BookId = bookId,
                BorrowDate = DateTime.UtcNow.AddDays(-2),
                DueDate = dueDate ?? DateTime.UtcNow.AddDays(7),
                ReturnDate = returnDate,
                CreatedAt = DateTime.UtcNow,
            };
        }

        private static BorrowingRequest CreateBorrowingRequest(
            int id = 1,
            string userId = "user-1",
            int bookId = 2,
            BorrowingRequestStatus status = BorrowingRequestStatus.Pending,
            DateTime? pickupExpiresAt = null)
        {
            return new BorrowingRequest
            {
                BorrowingRequestId = id,
                UserId = userId,
                BookId = bookId,
                Status = status,
                RequestedAt = DateTime.UtcNow.AddDays(-1),
                PickupExpiresAt = pickupExpiresAt,
                CreatedAt = DateTime.UtcNow.AddDays(-1),
            };
        }


        [Fact]
        public async Task GetAllAsync_Should_Return_Paginated_BorrowRecords()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));

            context.BorrowRecords.AddRange(
                CreateBorrowRecord(1),
                CreateBorrowRecord(2)
            );

            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync(CreateUserDto());

            var result = await service.GetAllAsync(null, null, null, 1, 10);

            result.Should().NotBeNull();
            result.Data.Should().HaveCount(2);
            result.Meta.Total.Should().Be(2);
        }

        [Fact]
        public async Task GetAllAsync_Should_Filter_Overdue_Records()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));

            context.BorrowRecords.AddRange(
                CreateBorrowRecord(1, dueDate: DateTime.UtcNow.AddDays(-1)),
                CreateBorrowRecord(2)
            );

            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync(CreateUserDto());

            var result = await service.GetAllAsync(null, "overdue");

            result.Data.Should().HaveCount(1);
        }


        [Fact]
        public async Task GetAllByUserIdAsync_Should_Return_Only_User_Records()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.AddRange(
                CreateBorrowRecord(1, userId: "user-1"),
                CreateBorrowRecord(2, userId: "user-2")
            );

            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync(CreateUserDto());

            var result = await service.GetAllByUserIdAsync("user-1", "user-1", false, null, null);

            result.Data.Should().HaveCount(1);
            result.Data.First().User!.Id.Should().Be("user-1");
        }

        [Fact]
        public async Task GetAllByUserIdAsync_Should_Forbid_Another_Users_Records()
        {
            var service = CreateService();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.GetAllByUserIdAsync("user-2", "user-1", false, null, null));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task GetAllByUserIdAsync_Should_Allow_Admin_To_Read_Another_Users_Records()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-2"));

            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync(CreateUserDto("user-2"));

            var result = await service.GetAllByUserIdAsync("user-2", "admin-1", true, null, null);

            result.Data.Should().HaveCount(1);
            result.Data.First().User!.Id.Should().Be("user-2");
        }


        [Fact]
        public async Task GetById_Should_Return_BorrowRecord_When_Exists()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1));
            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync(CreateUserDto());

            var result = await service.GetById(1, "user-1", false);

            result.Should().NotBeNull();
            result!.BorrowRecordId.Should().Be(1);
        }

        [Fact]
        public async Task GetById_Should_Return_Null_When_Not_Found()
        {
            var service = CreateService();

            var result = await service.GetById(999, "user-1", false);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GetById_Should_Forbid_Another_Users_Record()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-2"));
            await context.SaveChangesAsync();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.GetById(1, "user-1", false));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task GetById_Should_Allow_Admin_To_Read_Another_Users_Record()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-2"));
            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById("user-2"))
                .ReturnsAsync(CreateUserDto("user-2"));

            var result = await service.GetById(1, "admin-1", true);

            result.Should().NotBeNull();
            result!.User!.Id.Should().Be("user-2");
        }

        [Fact]
        public async Task GetByReceiptIdAsync_Should_Return_Verification_Details_When_Exists()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1, "Clean Code", "Robert Martin"));
            context.BorrowRecords.Add(CreateBorrowRecord(1));
            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1", "uni-1"));

            var result = await service.GetByReceiptIdAsync("receipt-1");

            result.Should().NotBeNull();
            result!.ReceiptId.Should().Be("receipt-1");
            result.UniversityId.Should().Be("uni-1");
            result.UserFullName.Should().Be("Test User");
            result.BookTitle.Should().Be("Clean Code");
            result.BookAuthor.Should().Be("Robert Martin");
            result.IsOverdue.Should().BeFalse();
        }

        [Fact]
        public async Task GetByReceiptIdAsync_Should_Flag_Overdue_Records()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, dueDate: DateTime.UtcNow.AddDays(-1)));
            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto());

            var result = await service.GetByReceiptIdAsync("receipt-1");

            result.Should().NotBeNull();
            result!.IsOverdue.Should().BeTrue();
        }

        [Fact]
        public async Task GetByReceiptIdAsync_Should_Return_Null_When_Not_Found()
        {
            var service = CreateService();

            var result = await service.GetByReceiptIdAsync("missing-receipt");

            result.Should().BeNull();
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Create_Record()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);


            context.Books.Add(CreateBook(1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();
            result!.User!.Id.Should().Be("user-1");
            result.ReceiptId.Should().NotBeNullOrEmpty();

            _borrowingNotificationServiceMock.Verify(n => n.SendLoanCheckedOutAsync(
                It.Is<UserDto>(u => u.Id == "user-1"),
                "Test Title",
                result.DueDate,
                result.ReceiptId), Times.Once);
        }


        [Fact]
        public async Task AddBorrowRecordAsync_Should_Throw_When_User_Not_Found()
        {
            var service = CreateService();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById(It.IsAny<string>()))
                .ReturnsAsync((UserDto?)null);

            var dto = new AddBorrowRecordDto
            {
                UserId = "invalid-user",
                BookId = 1
            };

            await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto)
            );
        }


        [Fact]
        public async Task AddBorrowRecordAsync_Should_Use_Configured_LoanDays_For_DueDate()
        {
            var service = CreateService(new LoanPolicy { LoanDays = 7, MaxActiveBorrows = 5 });
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();
            result!.DueDate.Should().BeCloseTo(dto.BorrowDate.AddDays(7), TimeSpan.FromSeconds(1));
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Enforce_Configured_MaxActiveBorrows()
        {
            var service = CreateService(new LoanPolicy { MaxActiveBorrows = 1 });
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-1"));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto)
            );
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Reject_Pending_User()
        {
            var service = CreateService();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1", status: UserStatus.Pending));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Reject_Blocked_User()
        {
            var service = CreateService();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1", status: UserStatus.Blocked));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Count_Open_Requests_Toward_Limit()
        {
            var service = CreateService(new LoanPolicy { MaxActiveBorrows = 1 });
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowingRequests.Add(CreateBorrowingRequest(1, bookId: 2));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto));

            exception.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Reject_Duplicate_Active_Loan()
        {
            var service = CreateService(new LoanPolicy { MaxActiveBorrows = 5 });
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-1", bookId: 1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Reject_Open_Request_For_Same_Title()
        {
            var service = CreateService(new LoanPolicy { MaxActiveBorrows = 5 });
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            context.BorrowingRequests.Add(CreateBorrowingRequest(1, bookId: 1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.AddBorrowRecordAsync(dto));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Decrement_Availability_Once()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();

            var storedBook = await new LibraryMSContext(_dbContextOptions).Books.FindAsync(1);
            storedBook!.AvailableCopies.Should().Be(9);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Not_Create_A_Reservation()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();
            result!.BorrowingRequestId.Should().BeNull();

            var requestCount = await new LibraryMSContext(_dbContextOptions)
                .BorrowingRequests.CountAsync();
            requestCount.Should().Be(0);
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Record_Processing_Staff()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);

            context.Books.Add(CreateBook(1));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                ProcessedByUserId = "admin-1",
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();
            result!.ProcessedByUserId.Should().Be("admin-1");

            var storedRecord = await new LibraryMSContext(_dbContextOptions)
                .BorrowRecords.FindAsync(result.BorrowRecordId);
            storedRecord!.ProcessedByUserId.Should().Be("admin-1");
        }

        [Fact]
        public async Task AddBorrowRecordAsync_Should_Expire_Due_Request_Before_Counting()
        {
            var service = CreateService(new LoanPolicy { MaxActiveBorrows = 1 });
            var context = new LibraryMSContext(_dbContextOptions);

            var availableBook = CreateBook(1);
            var reservedBook = CreateBook(2);
            reservedBook.AvailableCopies = 0;

            context.Books.AddRange(availableBook, reservedBook);
            context.BorrowingRequests.Add(CreateBorrowingRequest(
                1,
                bookId: 2,
                status: BorrowingRequestStatus.Approved,
                pickupExpiresAt: DateTime.UtcNow.AddDays(-1)));
            await context.SaveChangesAsync();

            _validationServiceMock
                .Setup(v => v.ValidateAsync(It.IsAny<AddBorrowRecordDto>()))
                .Returns(Task.CompletedTask);

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var dto = new AddBorrowRecordDto
            {
                UserId = "user-1",
                BookId = 1,
                BorrowDate = DateTime.UtcNow
            };

            var result = await service.AddBorrowRecordAsync(dto);

            result.Should().NotBeNull();

            var verifyContext = new LibraryMSContext(_dbContextOptions);
            var expiredRequest = await verifyContext.BorrowingRequests.FindAsync(1);
            expiredRequest!.Status.Should().Be(BorrowingRequestStatus.Expired);

            var releasedBook = await verifyContext.Books.FindAsync(2);
            releasedBook!.AvailableCopies.Should().Be(1);
        }

        [Fact]
        public async Task ReturnBorrowedRecordAsync_Should_Return_True()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);
            var book = CreateBook(1);
            book.AvailableCopies = book.TotalCopies - 1;
            context.Books.Add(book);
            context.BorrowRecords.Add(CreateBorrowRecord(1));
            await context.SaveChangesAsync();

            _userServiceMock
                .Setup(u => u.GetById("user-1"))
                .ReturnsAsync(CreateUserDto("user-1"));

            var result = await service.ReturnBorrowedRecordAsync(1, "user-1", Roles.User);

            result.Should().BeTrue();

            _borrowingNotificationServiceMock.Verify(n => n.SendLoanReturnedAsync(
                It.Is<UserDto>(u => u.Id == "user-1"),
                "Test Title",
                It.IsAny<DateTime>(),
                "receipt-1"), Times.Once);
        }

        [Fact]
        public async Task ReturnBorrowedRecordAsync_Should_Forbid_Another_Users_Record()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);
            context.Books.Add(CreateBook(1));
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-2"));
            await context.SaveChangesAsync();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.ReturnBorrowedRecordAsync(1, "user-1", Roles.User));

            exception.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);

            var storedRecord = await new LibraryMSContext(_dbContextOptions).BorrowRecords.FindAsync(1);
            storedRecord!.ReturnDate.Should().BeNull();
        }

        [Fact]
        public async Task ReturnBorrowedRecordAsync_Should_Allow_Admin_To_Return_Another_Users_Record()
        {
            var service = CreateService();
            var context = new LibraryMSContext(_dbContextOptions);
            var book = CreateBook(1);
            book.AvailableCopies = book.TotalCopies - 1;
            context.Books.Add(book);
            context.BorrowRecords.Add(CreateBorrowRecord(1, userId: "user-2"));
            await context.SaveChangesAsync();

            var result = await service.ReturnBorrowedRecordAsync(1, "admin-1", Roles.Admin);

            result.Should().BeTrue();
        }

        [Fact]
        public async Task ReturnBorrowedRecordAsync_Should_Throw_NotFound_When_Record_Missing()
        {
            var service = CreateService();

            var exception = await Assert.ThrowsAsync<ApiException>(() =>
                service.ReturnBorrowedRecordAsync(999, "user-1", Roles.User));

            exception.StatusCode.Should().Be((int)HttpStatusCode.NotFound);
        }

    }
}
