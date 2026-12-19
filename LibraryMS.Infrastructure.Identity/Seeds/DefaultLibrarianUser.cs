using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Identity.Seeds
{
    public static class DefaultLibrarianUser
    {
        private const string DefaultLibrarianPassword = "Pa$$word123";

        public static async Task SeedAsync(UserManager<User> userManager, ILogger logger)
        {
            var now = DateTime.UtcNow;
            var user = new User
            {
                Name = "Default",
                LastName = "Librarian",
                UserName = "DefaultLibrarian",
                Email = "librarian@example.com",
                EmailConfirmed = true,
                JoinedAt = now,
                Status = UserStatus.Approved,
                UniversityId = "2026-0002",
                CreatedAt = now
            };

            await SeedUserHelper.SeedUserAsync(userManager, user, DefaultLibrarianPassword, Roles.Librarian, logger);
        }
    }
}
