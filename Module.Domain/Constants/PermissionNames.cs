namespace Module.Domain.Constants;

public static class PermissionNames
{
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string RolesRead = "roles.read";
    public const string RolesManage = "roles.manage";
    public const string PermissionsRead = "permissions.read";
    public const string UploadsRead = "uploads.read";
    public const string UploadsCreate = "uploads.create";
    public const string UploadsDelete = "uploads.delete";
    public const string SystemRead = "system.read";

    public static readonly IReadOnlyList<(string Name, string Title)> All =
    [
        (UsersRead, "Ver usuarios"),
        (UsersManage, "Gestionar usuarios"),
        (RolesRead, "Ver roles"),
        (RolesManage, "Gestionar roles"),
        (PermissionsRead, "Ver permisos"),
        (UploadsRead, "Ver archivos"),
        (UploadsCreate, "Subir archivos"),
        (UploadsDelete, "Eliminar archivos"),
        (SystemRead, "Ver estado del sistema"),
    ];
}
