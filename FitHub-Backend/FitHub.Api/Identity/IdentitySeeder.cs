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
            userManager, "admin", "admin@fithub.local", configuration["SeedAccounts:AdminPassword"], Roles.Admin);

        await CreateUserAsync(
            userManager, "reception", "reception@fithub.local", configuration["SeedAccounts:ReceptionistPassword"], Roles.Receptionist);
    }

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName,
        string email,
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

            user = new ApplicationUser
            {
                UserName = userName,
                Email = email
            };

            // Identity hashes the password before saving it
            EnsureSucceeded(await userManager.CreateAsync(user, password));
        }
        else if (string.IsNullOrWhiteSpace(user.Email))
        {
            user.Email = email;
            EnsureSucceeded(await userManager.UpdateAsync(user));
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