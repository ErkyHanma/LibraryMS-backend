using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Identity.Seeds
{
    internal static class SeedUserHelper
    {
        public static async Task SeedUserAsync(
            UserManager<User> userManager,
            User user,
            string password,
            Roles role,
            ILogger logger)
        {
            var existingUser = await userManager.Users.FirstOrDefaultAsync(existing =>
                existing.Email == user.Email
                || existing.UserName == user.UserName
                || existing.UniversityId == user.UniversityId);

            if (existingUser != null)
            {
                logger.LogInformation(
                    "Skipped seeding user '{Email}' because a matching account already exists",
                    user.Email);
                return;
            }

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to create seed user '{user.Email}': {string.Join(", ", createResult.Errors.Select(error => error.Description))}");
            }

            var roleResult = await userManager.AddToRoleAsync(user, role.ToString());
            if (!roleResult.Succeeded)
            {
                await userManager.DeleteAsync(user);
                throw new InvalidOperationException(
                    $"Failed to assign role '{role}' to seed user '{user.Email}': {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }
    }
}
