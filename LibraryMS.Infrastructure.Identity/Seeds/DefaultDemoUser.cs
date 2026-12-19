using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Identity.Seeds
{
    public static class DefaultDemoUser
    {
        private const string DefaultDemoPassword = "DemoPa$$word123";

        public static async Task SeedAsync(UserManager<User> userManager, ILogger logger)
        {
            var now = DateTime.UtcNow;
            var user = new User
            {
                Name = "Demo",
                LastName = "User",
                UserName = "DemoUser",
                Email = "demo@example.com",
                EmailConfirmed = true,
                JoinedAt = now,
                Status = UserStatus.Approved,
                UniversityId = "2025-0000",
                CreatedAt = now
            };

            await SeedUserHelper.SeedUserAsync(userManager, user, DefaultDemoPassword, Roles.Demo, logger);
        }
    }
}
