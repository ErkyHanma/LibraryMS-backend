using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Identity.Seeds
{
    public static class DefaultUser
    {
        private const string DefaultUserPassword = "Pa$$word123";

        public static async Task SeedAsync(UserManager<User> userManager, ILogger logger)
        {
            var now = DateTime.UtcNow;
            var user = new User
            {
                Name = "Edward",
                LastName = "Elric",
                UserName = "DefaultUser",
                Email = "user@example.com",
                EmailConfirmed = true,
                JoinedAt = now,
                Status = UserStatus.Approved,
                UniversityId = "2026-0001",
                CreatedAt = now
            };

            await SeedUserHelper.SeedUserAsync(userManager, user, DefaultUserPassword, Roles.User, logger);
        }
    }
}
