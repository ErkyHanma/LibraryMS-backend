using FluentAssertions;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using LibraryMS.Infrastructure.Identity.Seeds;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LibraryMS.Tests.IntegrationTests.Identity.Seeds
{
    public class IdentitySeedTest
    {
        [Fact]
        public async Task DemoSeeds_Should_Be_Skipped_When_DemoData_Is_Disabled()
        {
            await using var provider = BuildIdentityProvider();
            using var scope = provider.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var config = BuildConfig(new Dictionary<string, string?>());

            await DefaultRoles.SeedAsync(roleManager);
            await DefaultAdminUser.SeedAsync(userManager, config, seedDemoData: false, NullLogger.Instance);

            (await userManager.Users.CountAsync()).Should().Be(0);
        }

        private static IConfiguration BuildConfig(Dictionary<string, string?> values)
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build();
        }

        private static ServiceProvider BuildIdentityProvider()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<IdentityContext>(options =>
                options.UseInMemoryDatabase($"IdentitySeedDb_{Guid.NewGuid()}"));
            services.AddIdentityCore<User>()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<IdentityContext>();

            return services.BuildServiceProvider();
        }
    }
}
