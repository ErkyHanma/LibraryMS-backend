using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Identity.Seeds
{
    public static class DefaultAdminUser
    {
        private const string DefaultAdminPassword = "Pa$$word123";
        private const string DefaultAdminUniversityId = "ADMIN-0000";

        public static async Task SeedAsync(
            UserManager<User> userManager,
            IConfiguration config,
            bool seedDemoData,
            ILogger logger)
        {
            var bootstrapEmail = config["Seed:AdminEmail"]?.Trim();
            var bootstrapPassword = config["Seed:AdminPassword"];

            if (!string.IsNullOrWhiteSpace(bootstrapEmail) && !string.IsNullOrWhiteSpace(bootstrapPassword))
            {
                var bootstrapCreatedAt = DateTime.UtcNow;
                var bootstrapAdmin = new User
                {
                    Name = "Library",
                    LastName = "Administrator",
                    UserName = bootstrapEmail,
                    Email = bootstrapEmail,
                    EmailConfirmed = true,
                    JoinedAt = bootstrapCreatedAt,
                    Status = UserStatus.Approved,
                    UniversityId = DefaultAdminUniversityId,
                    CreatedAt = bootstrapCreatedAt
                };

                await SeedUserHelper.SeedUserAsync(
                    userManager,
                    bootstrapAdmin,
                    bootstrapPassword,
                    Roles.Admin,
                    logger);
                return;
            }

            if (!seedDemoData)
                return;

            var now = DateTime.UtcNow;
            var user = new User
            {
                Name = "Carlos",
                LastName = "Rodriguez",
                UserName = "DefaultAdmin",
                Email = "admin@example.com",
                EmailConfirmed = true,
                JoinedAt = now,
                Status = UserStatus.Approved,
                UniversityId = "2026-0000",
                CreatedAt = now
            };

            await SeedUserHelper.SeedUserAsync(userManager, user, DefaultAdminPassword, Roles.Admin, logger);
        }
    }
}
