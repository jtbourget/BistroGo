using BistroGo.Core.Identity;
using BistroGo.Core.Interfaces;
using BistroGo.Core.Scheduling;
using BistroGo.Data.DataAccess;
using BistroGo.Data.Identity;
using BistroGo.Data.Repositories;
using BistroGo.Data.Services;
using BistroGo.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddControllers();

builder.Services.AddDbContext<BistroGoDBContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IMenuItemRepository, EfMenuItemRepository>();

builder.Services.AddScoped<ICartService, EfCartService>();
builder.Services.AddScoped<IMenuCategoryRepository, EfCategoryRepository>();
builder.Services.AddScoped<IOrderRepository, EfOrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderItemRepository, EfOrderItemRepository>();
builder.Services.AddScoped<IPickupTimeSlotRepository, EfPickupTimeSlotRepository>();
builder.Services.AddScoped<IReviewRepository, EfReviewRepository>();
builder.Services.AddScoped<IExpenseRepository, EfExpenseRepository>();
// The clock and pickup-slot settings, used by OrderService and PickupSlotService in restaurant local time.
builder.Services.Configure<PickupSlotOptions>(builder.Configuration.GetSection(PickupSlotOptions.SectionName));
builder.Services.AddSingleton<TimeProvider>(sp =>
{
    var options = sp.GetRequiredService<IOptions<PickupSlotOptions>>().Value;
    return new RestaurantTimeProvider(RestaurantTimeProvider.ResolveTimeZone(options.TimeZoneId));
});
builder.Services.AddScoped<IPickupSlotService, PickupSlotService>();
builder.Services.AddHostedService<PickupSlotGeneratorService>();

// API Clients
var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7242/";

const string ApiKeyHeader = "X-Api-Key";   // must match ApiKeyMiddleware.HeaderName in the API
var apiKey = builder.Configuration["ApiSettings:Key"]
    ?? builder.Configuration["ApiSettings__Key"]
    ?? "";

// Registers a typed HTTP client that always sends the shared key to the API.
void AddApiClient<T>() where T : class =>
    builder.Services.AddHttpClient<T>(c =>
    {
        var rawUrl = (apiBaseUrl ?? "").Trim().Trim('"');
        if (!string.IsNullOrEmpty(rawUrl))
        {
            if (!rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                rawUrl = "https://" + rawUrl;
            }

            if (Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
            {
                c.BaseAddress = uri;
            }
        }

        var key = (apiKey ?? "").Trim().Trim('"');
        if (!string.IsNullOrWhiteSpace(key))
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation(ApiKeyHeader, key);
        }
    });

AddApiClient<CategoryApiClient>();
AddApiClient<MenuItemApiClient>();
AddApiClient<OrderApiClient>();
AddApiClient<PickupSlotApiClient>();
AddApiClient<ReviewApiClient>();
AddApiClient<ExpenseApiClient>();
AddApiClient<TaxRateApiClient>();
builder.Services.AddScoped<ICartPricingService, CartPricingService>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.SignIn.RequireConfirmedAccount = false;
})
    .AddEntityFrameworkStores<BistroGoDBContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

var app = builder.Build();

// Apply any pending migrations and seed data on startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<BistroGoDBContext>();
    dbContext.Database.Migrate();

    // Keep today and the next two days stocked with pickup slots on startup;
    // PickupSlotGeneratorService refreshes the rolling window periodically while running.
    var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
    await PickupSlotGeneratorService.EnsureUpcomingSlotsAsync(scope.ServiceProvider, timeProvider);
}

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    foreach (var role in new[] { RoleNames.Customer, RoleNames.KitchenStaff, RoleNames.Manager })
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var adminEmail = "manager@bistrogo.com";
    if (await userManager.FindByEmailAsync(adminEmail) == null)
    {
        var adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FirstName = "System",
            LastName = "Manager"
        };
        var result = await userManager.CreateAsync(adminUser, "Manager@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(adminUser, RoleNames.Manager);
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Serve runtime-uploaded files in wwwroot (e.g., menu images uploaded via Manage Inventory)
// alongside build-time assets handled by MapStaticAssets().
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllers();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
