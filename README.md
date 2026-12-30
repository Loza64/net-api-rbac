# RBAC API · .NET 10 + Oracle

API REST de usuarios, roles y permisos con JWT, refresh token rotativo en cookie `HttpOnly` y jerarquía de roles.

![Arquitectura](docs/images/architecture.svg)

## Qué incluye

- **Sesión segura:** JWT de 15 min guardado en memoria y refresh token de 7 días en cookie `HttpOnly`, con rotación y detección de reuso.
- **Permisos por endpoint:** `[HasPermission("users.read")]`, consultados en el servidor con caché de 2 min que se invalida al cambiar un rol.
- **Jerarquía de roles:** solo gestionas roles y usuarios de nivel inferior al tuyo, y nunca otorgas permisos que no tienes.
- **Protección de cuentas:** bloqueo de 15 min tras 5 intentos fallidos, rate limiting y la misma respuesta si el usuario no existe.
- **Errores JSON uniformes** con `traceId`, sin detalles internos fuera de `Development`.
- **Archivos en Cloudinary** con circuit breaker y limpieza automática de los que nadie usa.
- **Configuración obligatoria:** si falta una clave, la API no arranca y te dice cuál es.

**Stack:** .NET 10 · ASP.NET Core · EF Core 10 · Oracle 19c · FluentValidation · BCrypt · Polly · Cloudinary · xUnit

## Inicio rápido

Requisitos: SDK de .NET 10, Oracle en ejecución y `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

**1. Secretos.** En Visual Studio, clic derecho en `Module.Api` → **Administrar secretos de usuario**:

```json
{
  "ConnectionStrings:Default": "User Id=RBAC-NET;Password=...;Data Source=localhost:1521/ORCLCDB",
  "Jwt:Key": "clave-aleatoria-de-al-menos-32-caracteres",
  "SuperAdmin:Email": "admin@example.com",
  "SuperAdmin:Password": "Contraseña-segura-1",
  "Cloudinary:CloudName": "...",
  "Cloudinary:ApiKey": "...",
  "Cloudinary:ApiSecret": "..."
}
```

El resto de valores ya está en `Module.Api/appsettings.json`.

**2. Arrancar.**

```powershell
dotnet run --project .\Module.Api --launch-profile https
```

En `Development` se aplican las migraciones y se crean los permisos, los roles base y el super admin.

**3. Probar.** La documentación interactiva está en **http://localhost:3500/scalar-api**.

## Base de datos

![Base de datos](docs/images/database.svg)

## Cómo se procesa una petición

![Recorrido de una petición](docs/images/request-flow.svg)

## Sesión

![Sesión con access token y refresh token](docs/images/session.svg)

## Roles y jerarquía

| Rol | Nivel | Notas |
|---|---|---|
| `SUPER_ADMIN` | 100 | Todos los permisos; protegido; uno solo, creado al arrancar |
| `ADMIN` | 50 | Rol base; nace sin permisos |
| `USER` | 0 | Rol del registro público; nace con `uploads.create` |
| Personalizados | 0 a 99 | Se crean desde la API |

Los **permisos** dicen *qué* puedes hacer; el **nivel** dice *sobre quién*. Un rol del mismo nivel es un par y no se puede tocar.

## Errores

Todas las respuestas de error tienen la misma forma:

```json
{ "status": 403, "message": "No tienes el permiso requerido: users.manage.", "traceId": "0HN8..." }
```

## Comandos

| Tarea | Comando |
|---|---|
| Pruebas | `dotnet test` |
| Solo unitarias | `dotnet test --filter "FullyQualifiedName~Module.Test.Unit"` |
| Flujos críticos | `dotnet test --filter "Category=critical-path"` |
| Nueva migración | `dotnet ef migrations add Nombre --project .\Module.Infrastructure --startup-project .\Module.Api --output-dir Persistence\Migrations` |
| Docker | `docker compose up -d --build` |

En Docker, la API queda detrás del nginx global en `http://api-rbac.localhost` y se configura con `.env` (plantilla: `.env.example`).

## Documentación

| Documento | Contenido |
|---|---|
| [Configuración](docs/configuracion.md) | Todas las variables, User Secrets y CORS |
| [Reglas de negocio](docs/reglas-de-negocio.md) | Autenticación, permisos, jerarquía, códigos de error y super admin |
| [Archivos](docs/archivos.md) | Uploads, fotos de perfil y cómo usarlos en un módulo nuevo |
| [Desarrollo](docs/desarrollo.md) | Migraciones, pruebas, cobertura y paquetes |
| [Despliegue](docs/despliegue.md) | Docker, nginx y producción |
| [Roadmap](ROADMAP.md) | Pendientes |
