using LibraryMS.Core.Application.Dtos.Auth;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Settings;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Entities;
using LibraryMS.Infrastructure.Identity.Seeds;
using LibraryMS.Infrastructure.Identity.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;
using System.Text;

namespace LibraryMS.Infrastructure.Identity.IOC
{
    public static class ServiceRegistration
    {
        public static void AddIdentityLayerIocForWebApi(this IServiceCollection services, IConfiguration config)
        {
            #region Configurations
            GeneralConfiguration(services, config);
            services.Configure<JwtSettings>(config.GetSection("JwtSettings"));
            #endregion

            #region Identity 
            services.Configure<IdentityOptions>(opt =>
            {
                opt.Password.RequiredLength = 8;
                opt.Password.RequireDigit = true;
                opt.Password.RequireNonAlphanumeric = true;
                opt.Password.RequireLowercase = true;
                opt.Password.RequireUppercase = true;

                opt.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                opt.Lockout.MaxFailedAccessAttempts = 5;

                opt.User.RequireUniqueEmail = true;
                opt.SignIn.RequireConfirmedEmail = true;
            });

            // Identity System Registration
            services.AddIdentityCore<User>()
                .AddSignInManager()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<IdentityContext>()
                .AddTokenProvider<DataProtectorTokenProvider<User>>(TokenOptions.DefaultProvider);


            // Identity Tokens lifetime configuration
            services.Configure<DataProtectionTokenProviderOptions>(opt =>
            {
                opt.TokenLifespan = TimeSpan.FromHours(12);
            });


            // Identity Authentication Configuration
            services.AddAuthentication(opt =>
            {
                opt.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                opt.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                opt.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(opt =>
            {
                opt.RequireHttpsMetadata = false;
                opt.SaveToken = false;
                opt.MapInboundClaims = false;
                opt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    RoleClaimType = "roles",
                    ValidIssuer = config["JwtSettings:Issuer"],
                    ValidAudience = config["JwtSettings:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JwtSettings:SecretKey"] ?? "")),
                };
                opt.Events = new JwtBearerEvents()
                {
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        var userId = principal?.FindFirst("uid")?.Value;

                        if (principal == null)
                        {
                            context.Fail("The token does not identify a user.");
                            return;
                        }

                        if (string.IsNullOrEmpty(userId))
                        {
                            context.Fail("The token does not identify a user.");
                            return;
                        }

                        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
                        var identityContext = context.HttpContext.RequestServices.GetRequiredService<IdentityContext>();
                        var user = await userManager.FindByIdAsync(userId);

                        if (user == null)
                        {
                            context.Fail("The account is inactive.");
                            return;
                        }

                        if (user.Status == UserStatus.Blocked)
                        {
                            context.Fail("The account is inactive.");
                            return;
                        }

                        var hasUnacceptedStaffInvitation = await identityContext.StaffInvitations
                            .AnyAsync(invitation => invitation.UserId == userId && invitation.AcceptedAtUtc == null);

                        if (hasUnacceptedStaffInvitation)
                        {
                            context.Fail("The staff invitation has not been accepted.");
                            return;
                        }

                        var currentRoles = await userManager.GetRolesAsync(user);
                        var roleClaimType = context.Options.TokenValidationParameters.RoleClaimType;
                        var tokenRoles = principal.FindAll(roleClaimType)
                            .Select(claim => claim.Value)
                            .ToArray();

                        if (currentRoles.Count != tokenRoles.Length)
                        {
                            context.Fail("The account role has changed.");
                            return;
                        }

                        if (currentRoles.Any(role => !tokenRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
                        {
                            context.Fail("The account role has changed.");
                        }
                    },
                    OnChallenge = c =>
                    {
                        c.HandleResponse();
                        c.Response.StatusCode = 401;
                        c.Response.ContentType = "application/json";
                        var result = JsonConvert.SerializeObject(new JwtResponseDto
                        {
                            HasError = true,
                            Error = "You are not Authorized"
                        });
                        return c.Response.WriteAsync(result);
                    },
                    OnForbidden = c =>
                    {
                        c.Response.StatusCode = 403;
                        c.Response.ContentType = "application/json";
                        var result = JsonConvert.SerializeObject(new JwtResponseDto { HasError = true, Error = "You are not Authorized to access this resource" });
                        return c.Response.WriteAsync(result);
                    }
                };
            }).AddCookie(IdentityConstants.ApplicationScheme, opt =>
            {
                opt.ExpireTimeSpan = TimeSpan.FromMinutes(180);
            });
            #endregion


            #region Services
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IStaffInvitationService, StaffInvitationService>();
            services.AddScoped<ISecurityAuditService, SecurityAuditService>();
            #endregion



        }

        #region Seeds
        public static async Task RunIdentitySeedAsync(
            this IServiceProvider service,
            IConfiguration config,
            bool seedDemoData)
        {
            using var scope = service.CreateScope();
            var servicesProvider = scope.ServiceProvider;

            var userManager = servicesProvider.GetRequiredService<UserManager<User>>();
            var roleManager = servicesProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var logger = servicesProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seeds.Identity");

            await DefaultRoles.SeedAsync(roleManager);
            await DefaultAdminUser.SeedAsync(userManager, config, seedDemoData, logger);

            if (!seedDemoData)
                return;

            await DefaultLibrarianUser.SeedAsync(userManager, logger);
            await DefaultUser.SeedAsync(userManager, logger);
            await DefaultDemoUser.SeedAsync(userManager, logger);
        }
        #endregion


        #region Private methods
        private static void GeneralConfiguration(IServiceCollection services, IConfiguration config)
        {

            #region Contexts
            var useMemoryDb = config.GetValue<bool>("UseInMemoryDatabase");
            var connectionString = config.GetValue<string>("ConnectionStrings:DefaultConnection");


            if (useMemoryDb)
            {
                services.AddDbContext<IdentityContext>(opt =>
                    opt.UseInMemoryDatabase("AppDb"));
            }
            else
            {
                services.AddDbContext<IdentityContext>(
                    (serviceProvider, options) =>
                    {
                        if (config.GetValue<bool>("EnableSensitiveDataLogging"))
                        {
                            options.EnableSensitiveDataLogging();
                        }

                        options.UseNpgsql(
                             connectionString,
                             options => options.MigrationsAssembly(typeof(IdentityContext).Assembly.FullName)
                        );
                    },
                    contextLifetime: ServiceLifetime.Scoped,
                    optionsLifetime: ServiceLifetime.Scoped
                );

            }

            #endregion

        }
        #endregion
    }
}
