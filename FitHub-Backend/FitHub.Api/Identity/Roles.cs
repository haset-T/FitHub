namespace FitHub.Api.Identity;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Receptionist = "Receptionist";
    public const string Trainer = "Trainer";
    public const string Member = "Member";
    public const string Customer = "Customer";

    public static readonly string[] All = [Admin, Receptionist, Trainer, Member, Customer];
}