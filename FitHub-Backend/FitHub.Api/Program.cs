using FitHub.Persistence;
using Microsoft.EntityFrameworkCore;
using FitHub.Application.MembershipPackages;
using FitHub.Application.DiscountOffers;
using FitHub.Application.DailyPasses;
using FitHub.Persistence.Repositories;
using FitHub.Api.ErrorHandling;
using FitHub.Api.Identity;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Identity;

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

// Identity: accounts, password rules and roles
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    // Uppercase, lowercase, number and symbol are required by default
    options.Password.RequiredLength = 8;
})
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<FitHubDbContext>();

builder.Services.AddScoped<IMembershipPackageRepository, MembershipPackageRepository>();
builder.Services.AddScoped<MembershipPackageService>();
builder.Services.AddScoped<IDiscountOfferRepository, DiscountOfferRepository>();
builder.Services.AddScoped<DiscountOfferService>();
builder.Services.AddScoped<IDailyPassSettingRepository, DailyPassSettingRepository>();
builder.Services.AddScoped<DailyPassSettingService>();

var app = builder.Build();

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FitHub API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();