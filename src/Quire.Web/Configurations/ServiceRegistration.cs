using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.Configurations;

public static class ServiceRegistration
{
    public static void AddStoreOptions(this IServiceCollection services, IConfiguration configuration)
    {
        // ValidateOnStart: a wrong setting stops the app immediately with a clear message,
        // instead of failing later in front of a customer.
        services.AddOptions<ShopOptions>().Bind(configuration.GetSection(ShopOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<UploadOptions>().Bind(configuration.GetSection(UploadOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SecurityOptions>().Bind(configuration.GetSection(SecurityOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
    }

    public static void AddStoreDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "No database connection string was found. Set ConnectionStrings:DefaultConnection " +
                    "in user secrets, or ConnectionStrings__DefaultConnection as an environment variable.");
            }

            // Azure SQL sometimes drops a connection for a moment; retrying hides that from customers.
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
        });

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
    }

    public static void AddStoreIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                // Length protects more than forced symbols, so the rule is "long" rather than "complicated".
                options.Password.RequiredLength = 10;
                options.Password.RequiredUniqueChars = 5;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.User.RequireUniqueEmail = true;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // How soon a deactivated customer's existing login cookie stops working.
        services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.FromMinutes(1));

        var security = configuration.GetSection(SecurityOptions.SectionName).Get<SecurityOptions>() ?? new SecurityOptions();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "Quire.Auth";
            options.Cookie.HttpOnly = true; // JavaScript cannot read the cookie.
            options.Cookie.SameSite = SameSiteMode.Lax; // Other sites cannot send it with a form post.
            options.Cookie.SecurePolicy = CookiePolicyFor(security);
            options.ExpireTimeSpan = TimeSpan.FromDays(7);
            options.SlidingExpiration = true;
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Events.OnRedirectToLogin = context =>
            {
                // After a form post, the address cannot be opened again with a normal link,
                // so send the customer to the homepage after login instead.
                context.Response.Redirect(HttpMethods.IsGet(context.Request.Method)
                    ? context.RedirectUri
                    : $"{context.Request.PathBase}/Account/Login");
                return Task.CompletedTask;
            };
        });

        if (!string.IsNullOrWhiteSpace(security.DataProtectionKeysPath))
        {
            services.AddDataProtection()
                .SetApplicationName("Quire")
                .PersistKeysToFileSystem(new DirectoryInfo(security.DataProtectionKeysPath));
        }
    }

    /// <summary>
    /// Dependency injection: controllers ask for an interface and receive the class registered here.
    /// "Scoped" means one instance per web request, matching the lifetime of the DbContext.
    /// </summary>
    public static void AddStoreServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPricingService, PricingService>();
        services.AddSingleton<IOrderNumberGenerator, OrderNumberGenerator>();
        services.AddSingleton<IProductImageStorage, ProductImageStorage>();

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReviewService, ReviewService>();
    }

    public static void AddStoreWeb(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllersWithViews(options =>
            // Every POST must carry the hidden anti-forgery token, so another website
            // cannot submit a form on a signed-in customer's behalf (CSRF).
            options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

        services.AddRouting(options => options.LowercaseUrls = true);

        var security = configuration.GetSection(SecurityOptions.SectionName).Get<SecurityOptions>() ?? new SecurityOptions();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "Quire.Csrf";
            options.Cookie.SecurePolicy = CookiePolicyFor(security);
        });
        services.Configure<CookieTempDataProviderOptions>(options =>
        {
            options.Cookie.Name = "Quire.Messages";
            options.Cookie.SecurePolicy = CookiePolicyFor(security);
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicies.Auth, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = context.RequestServices
                            .GetRequiredService<IOptions<SecurityOptions>>().Value.AuthAttemptsPerMinute,
                        Window = TimeSpan.FromMinutes(1)
                    }));
        });
    }

    private static CookieSecurePolicy CookiePolicyFor(SecurityOptions security) =>
        security.RequireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
}

public static class RateLimitPolicies
{
    public const string Auth = "auth";
}
