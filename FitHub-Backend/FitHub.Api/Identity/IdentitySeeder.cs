using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Identity;

namespace FitHub.Api.Identity;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)));
            }
        }

        await CreateUserAsync(
            userManager, "admin", configuration["SeedAccounts:AdminPassword"], Roles.Admin);

        await CreateUserAsync(
            userManager, "reception", configuration["SeedAccounts:ReceptionistPassword"], Roles.Receptionist);
    }

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName,
        string? password,
        string role)
    {
        var user = await userManager.FindByNameAsync(userName);

        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    $"The starting password for '{userName}' is missing from user secrets.");
            }

            user = new ApplicationUser { UserName = userName };

            // Identity hashes the password before saving it
            EnsureSucceeded(await userManager.CreateAsync(user, password));
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role));
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Account setup failed: {errors}");
        }
    }
}