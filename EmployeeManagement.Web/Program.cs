using EmployeeManagement.Web.Data;
using EmployeeManagement.Web.Services;
using EmployeeManagement.Web.Services.Authentication;
using EmployeeManagement.Web.Services.Notifications;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var adminUsername = builder.Configuration["Admin:Username"]?.Trim();
var adminPassword = builder.Configuration["Admin:Password"];
if (string.IsNullOrWhiteSpace(adminUsername) || string.IsNullOrWhiteSpace(adminPassword))
{
    throw new InvalidOperationException(
        "Configure Admin:Username and Admin:Password using user secrets or environment variables.");
}

var passwordHasher = new PasswordHasher<string>();
var adminPasswordHash = passwordHasher.HashPassword(adminUsername, adminPassword);
var configuredLockoutPath = builder.Configuration["Admin:LockoutStoragePath"];
var lockoutStoragePath = string.IsNullOrWhiteSpace(configuredLockoutPath)
    ? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "admin-login-lockout.json")
    : Path.IsPathRooted(configuredLockoutPath)
        ? configuredLockoutPath
        : Path.Combine(builder.Environment.ContentRootPath, configuredLockoutPath);
lockoutStoragePath = Path.GetFullPath(lockoutStoragePath);

var webRootPath = Path.GetFullPath(
    builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
var relativeLockoutPath = Path.GetRelativePath(webRootPath, lockoutStoragePath);
var lockoutPathIsInsideWebRoot = relativeLockoutPath == "." ||
                                 (relativeLockoutPath != ".." &&
                                  !relativeLockoutPath.StartsWith(
                                      $"..{Path.DirectorySeparatorChar}",
                                      StringComparison.Ordinal) &&
                                  !Path.IsPathRooted(relativeLockoutPath));
if (lockoutPathIsInsideWebRoot)
{
    throw new InvalidOperationException("Administrator login lockout storage must be outside the web root.");
}

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton(new AdminCredential(adminUsername, adminPasswordHash));
builder.Services.AddSingleton<IPasswordHasher<string>>(passwordHasher);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new AdminLoginLockout(lockoutStoragePath, TimeProvider.System));
builder.Services.AddSingleton<EmployeePhotoStorage>();

//add database context
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("defaultConnection")));

builder.Services.Configure<SmtpSettings>(
    builder.Configuration.GetSection("Notifications:Smtp"));
builder.Services.AddScoped<INotificationProvider, InAppNotificationProvider>();
builder.Services.AddScoped<INotificationProvider, EmailNotificationProvider>();
builder.Services.AddScoped<IEmployeeNotificationDispatcher, EmployeeNotificationDispatcher>();

var app = builder.Build();

app.Services.GetRequiredService<EmployeePhotoStorage>().MoveLegacyFilesToPrivateStorage();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await MasterDataSeeder.SeedAsync(dbContext);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Account/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Employee}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
