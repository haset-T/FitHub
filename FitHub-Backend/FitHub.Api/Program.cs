using FitHub.Persistence;
using Microsoft.EntityFrameworkCore;
using FitHub.Application.Payments;
using FitHub.Application.CustomerMemberships;
using FitHub.Application.CustomerRecords;
using FitHub.Application.Events;
using FitHub.Application.Machines;
using FitHub.Application.Payments;
using FitHub.Application.MembershipPackages;
using FitHub.Application.DiscountOffers;
using FitHub.Application.DailyPasses;
using FitHub.Persistence.Repositories;
using FitHub.Api.ErrorHandling;
using FitHub.Api.Identity;
using FitHub.Api.Services;
using FitHub.Persistence.Identity;
using FitHub.Application.Email;
using FitHub.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddDbContext<FitHubDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Login is remembered with a cookie
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

// Identity: accounts, password rules, roles and sign-in
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    // Uppercase, lowercase, number and symbol are required by default
    options.Password.RequiredLength = 8;
    options.User.RequireUniqueEmail = true;
})
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<FitHubDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    options.TokenLifespan = TimeSpan.FromHours(1);
});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        await Results.Problem(
                detail: "Too many requests. Please try again later.",
                statusCode: StatusCodes.Status429TooManyRequests)
            .ExecuteAsync(context.HttpContext);
    };

    options.AddPolicy("password-reset", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "FitHub.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;

    // HTTPS only outside development
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;

    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;

    var existingOnValidatePrincipal = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = async context =>
    {
        if (existingOnValidatePrincipal is not null)
        {
            await existingOnValidatePrincipal(context);
        }

        if (context.Principal is null)
        {
            return;
        }

        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.GetUserAsync(context.Principal);
        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
        }
    };
});

// CSRF protection
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "FitHub.Antiforgery";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

builder.Services.AddScoped<IMembershipPackageRepository, MembershipPackageRepository>();
builder.Services.AddScoped<MembershipPackageService>();
builder.Services.AddScoped<IMachineRepository, MachineRepository>();
var configuredVideoPath = builder.Configuration["MachineVideos:StoragePath"];
var videoStoragePath = string.IsNullOrWhiteSpace(configuredVideoPath)
    ? Path.Combine("App_Data", "machine-videos")
    : configuredVideoPath;
var resolvedVideoStoragePath = Path.IsPathRooted(videoStoragePath)
    ? videoStoragePath
    : Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, videoStoragePath));
builder.Services.AddSingleton(new FitHub.Infrastructure.Machines.MachineVideoOptions
{
    StoragePath = resolvedVideoStoragePath
});
builder.Services.AddSingleton<IMachineVideoStorage, FitHub.Infrastructure.Machines.MachineVideoStorage>();
var configuredImagePath = builder.Configuration["MachineImages:StoragePath"];
var imageStoragePath = string.IsNullOrWhiteSpace(configuredImagePath)
    ? Path.Combine("App_Data", "machine-images")
    : configuredImagePath;
var resolvedImageStoragePath = Path.IsPathRooted(imageStoragePath)
    ? imageStoragePath
    : Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, imageStoragePath));
builder.Services.AddSingleton(new FitHub.Infrastructure.Machines.MachineImageOptions
{
    StoragePath = resolvedImageStoragePath
});
builder.Services.AddSingleton<IMachineImageStorage, FitHub.Infrastructure.Machines.MachineImageStorage>();
builder.Services.AddScoped<MachineService>();
builder.Services.AddScoped<IEventRepository, EventRepository>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<IAdminPaymentRepository, AdminPaymentRepository>();
builder.Services.AddScoped<AdminPaymentService>();
builder.Services.AddScoped<ICustomerRecordRepository, CustomerRecordRepository>();
builder.Services.AddScoped<CustomerRecordService>();
builder.Services.AddScoped<ICustomerMembershipRepository, CustomerMembershipRepository>();
builder.Services.AddScoped<CustomerMembershipService>();
builder.Services.AddScoped<IOnlinePaymentRepository, OnlinePaymentRepository>();
builder.Services.AddScoped<OnlinePaymentService>();
builder.Services.AddHttpClient<IChapaClient, ChapaClient>();
builder.Services.AddScoped<IDiscountOfferRepository, DiscountOfferRepository>();
builder.Services.AddScoped<DiscountOfferService>();
builder.Services.AddScoped<IDailyPassSettingRepository, DailyPassSettingRepository>();
builder.Services.AddScoped<DailyPassSettingService>();
builder.Services.AddScoped<IDeskDailyPassRepository, DeskDailyPassRepository>();
builder.Services.AddScoped<DeskDailyPassService>();
builder.Services.AddScoped<FitHub.Application.Reception.IReceptionDashboardRepository, ReceptionDashboardRepository>();
builder.Services.AddScoped<FitHub.Application.Reception.ReceptionDashboardService>();
builder.Services.AddScoped<FitHub.Application.Reception.IFollowUpsRepository, FollowUpsRepository>();
builder.Services.AddScoped<FitHub.Application.Reception.FollowUpsService>();
builder.Services.AddScoped<FitHub.Application.Admin.IAdminDashboardRepository, AdminDashboardRepository>();
builder.Services.AddScoped<FitHub.Application.Admin.AdminDashboardService>();
builder.Services.AddScoped<FitHub.Application.Admin.IAdminCustomersRepository, AdminCustomersRepository>();
builder.Services.AddScoped<FitHub.Application.Admin.AdminCustomersService>();
builder.Services.AddScoped<FitHub.Application.Admin.IAdminAuditLogRepository, AdminAuditLogRepository>();
builder.Services.AddScoped<FitHub.Application.Admin.AdminAuditLogService>();
builder.Services.AddScoped<FitHub.Application.Admin.IAuditLogger, AuditLogger>();
builder.Services.AddScoped<FitHub.Application.PolicySettings.IPolicySettingRepository, PolicySettingRepository>();
builder.Services.AddScoped<FitHub.Application.PolicySettings.PolicySettingService>();
builder.Services.AddScoped<FitHub.Application.Reports.IReportRepository, ReportRepository>();
builder.Services.AddScoped<FitHub.Application.Reports.ReportService>();
builder.Services.AddScoped<IEmailSender, MailKitEmailSender>();
builder.Services.AddHostedService<MembershipStatusSyncService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FitHub API v1");
        options.RoutePrefix = "swagger";

        // Adds the CSRF token to Swagger requests
        options.UseRequestInterceptor(
            "(req) => { const m = document.cookie.match(/(?:^|; )XSRF-TOKEN=([^;]*)/); if (m) { req.headers['X-XSRF-TOKEN'] = decodeURIComponent(m[1]); } return req; }");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<MustChangePasswordMiddleware>();
app.UseRateLimiter();
app.UseMiddleware<CsrfMiddleware>();

app.MapControllers();

app.Run();