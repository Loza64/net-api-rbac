namespace Module.Application.Common;

public record Actor(long Id, int Level, IReadOnlySet<string> Permissions)
{
    public void EnsureCanManageLevel(int level)
    {
        if (level >= Level)
            throw AppException.Forbidden("Solo puedes gestionar roles y usuarios de un nivel inferior al tuyo.");
    }

    public void EnsureCanGrant(IEnumerable<string> permissionNames)
    {
        var missing = permissionNames.Where(name => !Permissions.Contains(name)).OrderBy(name => name).ToList();
        if (missing.Count > 0)
            throw AppException.Forbidden($"No puedes otorgar permisos que no tienes: {string.Join(", ", missing)}");
    }
}
