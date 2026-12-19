using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LibraryMS.Infrastructure.Persistence.IOC
{
    public static class ServiceRegistration
    {
        public static void AddPersistenceLayerIOC(this IServiceCollection services, IConfiguration config)
        {
            #region Contexts
            if (config.GetValue<bool>("UseInMemoryDatabase"))
            {
                services.AddDbContext<LibraryMSContext>(options =>
                {
                    options.UseInMemoryDatabase("LibraryMSInMemoryDb");
                });
            }
            else
            {
                var connectionString = config.GetValue<string>("ConnectionStrings:DefaultConnection");

                services.AddDbContext<LibraryMSContext>(
                    (serviceProvider, options) =>
                    {
                        if (config.GetValue<bool>("EnableSensitiveDataLogging"))
                        {
                            options.EnableSensitiveDataLogging();
                        }

                        options.UseNpgsql(
                             connectionString,
                             options => options.MigrationsAssembly(typeof(LibraryMSContext).Assembly.FullName)
                        );
                    },
                    contextLifetime: ServiceLifetime.Scoped,
                    optionsLifetime: ServiceLifetime.Scoped
                );
            }
            #endregion


            #region Repositories
            services.AddScoped<IBookRepository, BookRepository>();
            services.AddScoped<IBorrowRecordRepository, BorrowRecordRepository>();
            services.AddScoped<IBorrowingRequestRepository, BorrowingRequestRepository>();
            services.AddScoped<IAccountRequestRepository, AccountRequestRepository>();
            services.AddScoped<ICategoryRepository, CategoryRepository>();
            #endregion


        }

        #region Seeds

        private static readonly string[] Categories =
        [
            "Science Fiction",
            "Fantasy",
            "Programming",
            "Mathematics",
            "Software Architecture",
            "Education",
            "Design",
            "Psychology",
            "Horror",
            "Non-Fiction",
            "Historical Fiction",
            "Thriller",
            "Biography",
            "Self-Help",
            "History"
        ];

        public static async Task RunLibrarySeedAsync(
            this IServiceProvider serviceProvider,
            IConfiguration config,
            bool seedDemoData)
        {
            if (!seedDemoData)
                return;

            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LibraryMSContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seeds.Library");

            await DefaultCategory.SeedAsync(context, Categories);

            if (string.IsNullOrWhiteSpace(config["Cloudinary:CloudName"])
                || string.IsNullOrWhiteSpace(config["Cloudinary:ApiKey"])
                || string.IsNullOrWhiteSpace(config["Cloudinary:ApiSecret"]))
            {
                logger.LogWarning("Skipping seed books because Cloudinary is not configured");
                return;
            }

            var cloudinaryService = scope.ServiceProvider.GetRequiredService<ICloudinaryService>();
            await DefaultBook.SeedAsync(context, cloudinaryService, logger);
        }

        #endregion
    }
}
