using FluentAssertions;
using LibraryMS.Core.Application.Dtos.Image;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Infrastructure.Persistence.Contexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LibraryMS.Tests.IntegrationTests.Persistence.Seeds
{
    public class DefaultBookSeedTest
    {
        private readonly DbContextOptions<LibraryMSContext> _dbContextOptions;

        public DefaultBookSeedTest()
        {
            _dbContextOptions = new DbContextOptionsBuilder<LibraryMSContext>()
                .UseInMemoryDatabase(databaseName: $"LibraryMSBookSeedDb_{Guid.NewGuid()}")
                .Options;
        }

        [Fact]
        public async Task SeedAsync_Should_Not_Duplicate_Books_Or_Reupload_Covers()
        {
            using var context = new LibraryMSContext(_dbContextOptions);
            await SeedCategoriesAsync(context);
            var cloudinary = CreateCloudinaryMock();

            await DefaultBook.SeedAsync(context, cloudinary.Object, NullLogger.Instance);
            await DefaultBook.SeedAsync(context, cloudinary.Object, NullLogger.Instance);

            (await context.Books.CountAsync()).Should().Be(5);
            cloudinary.Verify(
                service => service.UploadImageAsync(It.IsAny<IFormFile>(), "LibraryMS/books/covers"),
                Times.Exactly(5));
        }

        [Fact]
        public async Task SeedAsync_Should_Delete_Uploaded_Cover_When_Database_Save_Fails()
        {
            var failingOptions = new DbContextOptionsBuilder<LibraryMSContext>()
                .UseInMemoryDatabase(databaseName: $"LibraryMSBookSeedFailureDb_{Guid.NewGuid()}")
                .Options;
            await using var context = new FailingSaveLibraryMSContext(failingOptions);
            await SeedCategoriesAsync(context);
            context.FailNextBookSave = true;
            var cloudinary = CreateCloudinaryMock();

            await DefaultBook.SeedAsync(context, cloudinary.Object, NullLogger.Instance);

            cloudinary.Verify(
                service => service.DeleteImageAsync("key-1"),
                Times.Once);
            (await context.Books.CountAsync()).Should().Be(4);
        }

        private static Mock<ICloudinaryService> CreateCloudinaryMock()
        {
            var uploadCount = 0;
            var cloudinary = new Mock<ICloudinaryService>();
            cloudinary.Setup(service => service.UploadImageAsync(It.IsAny<IFormFile>(), "LibraryMS/books/covers"))
                .ReturnsAsync(() =>
                {
                    uploadCount++;
                    return new ImageUploadResultDto
                    {
                        FileImageUrl = $"https://example.com/cover-{uploadCount}.jpg",
                        FileImageKey = $"key-{uploadCount}"
                    };
                });
            cloudinary.Setup(service => service.DeleteImageAsync(It.IsAny<string>()))
                .ReturnsAsync(true);

            return cloudinary;
        }

        private static async Task SeedCategoriesAsync(LibraryMSContext context)
        {
            context.Categories.AddRange(
                new Category { Name = "Programming" },
                new Category { Name = "Education" },
                new Category { Name = "History" });
            await context.SaveChangesAsync();
        }

        private sealed class FailingSaveLibraryMSContext : LibraryMSContext
        {
            public FailingSaveLibraryMSContext(DbContextOptions<LibraryMSContext> options) : base(options)
            {
            }

            public bool FailNextBookSave { get; set; }

            public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                if (FailNextBookSave && ChangeTracker.Entries<Book>().Any(entry => entry.State == EntityState.Added))
                {
                    FailNextBookSave = false;
                    throw new DbUpdateException("Simulated book save failure");
                }

                return await base.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
