namespace Module.Domain.Constants;

public static class RoleLevels
{
    public const int SuperAdmin = 100;

    public const int Admin = 50;

    public const int User = 0;

    public const int Min = 0;

    public const int MaxAssignable = 99;

    public static readonly IReadOnlyDictionary<string, int> Fixed = new Dictionary<string, int>
    {
        [RoleNames.SuperAdmin] = SuperAdmin,
        [RoleNames.Admin] = Admin,
        [RoleNames.User] = User,
    };
}
