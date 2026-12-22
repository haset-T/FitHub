namespace FitHub.Application.PolicySettings;

public sealed record PolicySettingDefinition(
    string Key,
    string GroupKey,
    string Label,
    string DefaultValue,
    string DataType,
    bool IsActive = false,
    int? MaxLength = null,
    int? MinInt = null,
    int? MaxInt = null,
    IReadOnlyList<string>? AllowedValues = null);

public static class PolicySettingDefaults
{
    public const string GroupGymInfo = "gym_info";
    public const string GroupMembershipRules = "membership_rules";
    public const string GroupDailyPassRules = "daily_pass_rules";
    public const string GroupPaymentMethods = "payment_methods";
    public const string GroupFreezePolicy = "freeze_policy";

    // Group A: Gym info
    public const string GymName = "gym.name";
    public const string GymPhone = "gym.phone";
    public const string GymAddress = "gym.address";
    public const string GymOpeningHours = "gym.opening_hours";

    // Group B: Membership rules
    public const string MembershipExpiringSoonDays = "membership.expiring_soon_days";
    public const string MembershipGraceDays = "membership.grace_days";

    // Group C: Daily pass rules
    public const string DailyPassMaxDaysAhead = "daily_pass.max_days_ahead";

    // Group D: Payment methods
    public const string PaymentCashEnabled = "payment.cash_enabled";
    public const string PaymentBankTransferEnabled = "payment.bank_transfer_enabled";
    public const string PaymentChapaEnabled = "payment.chapa_enabled";
    public const string PaymentBankTransferInstructions = "payment.bank_transfer_instructions";

    // Group E: Freeze policy
    public const string FreezeAllowed = "freeze.allowed";
    public const string FreezeDays1Month = "freeze.days_1_month";
    public const string FreezeDays3MonthsPlus = "freeze.days_3_months_plus";
    public const string FreezeMinDays = "freeze.min_days";
    public const string FreezeMaxCountPerMembership = "freeze.max_count_per_membership";
    public const string FreezeExtendEndDate = "freeze.extend_end_date";
    public const string FreezeAllowedRoles = "freeze.allowed_roles";

    public static readonly IReadOnlyList<string> AllowedFreezeRoles =
        ["admin", "receptionist", "customer"];

    public static readonly IReadOnlyList<PolicySettingDefinition> All =
    [
        // Group A
        new(GymName, GroupGymInfo, "Gym name", "", "string", IsActive: false, MaxLength: 100),
        new(GymPhone, GroupGymInfo, "Phone", "", "string", IsActive: false, MaxLength: 30),
        new(GymAddress, GroupGymInfo, "Address", "", "string", IsActive: false, MaxLength: 200),
        new(GymOpeningHours, GroupGymInfo, "Opening hours", "", "string", IsActive: false, MaxLength: 300),

        // Group B
        new(MembershipExpiringSoonDays, GroupMembershipRules, "Expiring soon window (days)", "7", "int", IsActive: false, MinInt: 1, MaxInt: 90),
        new(MembershipGraceDays, GroupMembershipRules, "Grace days after expiry", "0", "int", IsActive: false, MinInt: 0, MaxInt: 30),

        // Group C
        new(DailyPassMaxDaysAhead, GroupDailyPassRules, "Daily pass max days ahead", "6", "int", IsActive: false, MinInt: 0, MaxInt: 30),

        // Group D
        new(PaymentCashEnabled, GroupPaymentMethods, "Cash enabled", "true", "bool", IsActive: false),
        new(PaymentBankTransferEnabled, GroupPaymentMethods, "Bank transfer enabled", "true", "bool", IsActive: false),
        new(PaymentChapaEnabled, GroupPaymentMethods, "Chapa online enabled", "true", "bool", IsActive: false),
        new(PaymentBankTransferInstructions, GroupPaymentMethods, "Bank transfer instructions", "", "string", IsActive: false, MaxLength: 500),

        // Group E
        new(FreezeAllowed, GroupFreezePolicy, "Freezing allowed", "false", "bool", IsActive: true),
        new(FreezeDays1Month, GroupFreezePolicy, "Memberships of 1 or 2 months", "7", "int", IsActive: true, MinInt: 0, MaxInt: 180),
        new(FreezeDays3MonthsPlus, GroupFreezePolicy, "Memberships of 3 months or longer", "30", "int", IsActive: true, MinInt: 0, MaxInt: 180),
        new(FreezeMinDays, GroupFreezePolicy, "Minimum freeze length (days)", "3", "int", IsActive: true, MinInt: 3, MaxInt: 90),
        new(FreezeMaxCountPerMembership, GroupFreezePolicy, "Maximum number of freezes per membership", "1", "int", IsActive: true, MinInt: 0, MaxInt: 12),
        new(FreezeExtendEndDate, GroupFreezePolicy, "End date moves forward by frozen days (always on)", "true", "bool", IsActive: true),
        new(FreezeAllowedRoles, GroupFreezePolicy, "Who can freeze", "admin", "roles", IsActive: true, AllowedValues: AllowedFreezeRoles)
    ];

    public static readonly IReadOnlyDictionary<string, PolicySettingDefinition> ByKey =
        All.ToDictionary(d => d.Key, StringComparer.Ordinal);
}
