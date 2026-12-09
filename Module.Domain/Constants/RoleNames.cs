namespace Module.Domain.Constants;

public static class RoleNames
{
    public const string SuperAdmin = "SUPER_ADMIN";

    public const string Admin = "ADMIN";

    public const string User = "USER";

    public static readonly IReadOnlyList<string> Base = [Admin, User];
}
