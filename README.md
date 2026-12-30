# RBAC API · .NET 10 + Oracle

[![CI](https://github.com/Loza64/net-api-rbac/actions/workflows/ci.yml/badge.svg)](https://github.com/Loza64/net-api-rbac/actions/workflows/ci.yml)
[![Docker Hub](https://img.shields.io/badge/Docker%20Hub-loza64%2Fnet--api--rbac-2496ED?logo=docker&logoColor=white)](https://hub.docker.com/r/loza64/net-api-rbac)

API REST de usuarios, roles y permisos con JWT, refresh token rotativo en cookie `HttpOnly` y jerarquía de roles.

![Arquitectura](docs/images/architecture.svg)

## Qué incluye

- **Sesión segura:** JWT de 15 min en memoria y refresh token en cookie `HttpOnly`, con rotación y detección de reuso.
- **Permisos por endpoint** (`[HasPermission("users.read")]`) y **jerarquía de roles** por nivel.
- **Protección de cuentas:** bloqueo tras 5 intentos fallidos y rate limiting.
- **Errores JSON uniformes** con `traceId`.
- **Archivos en Cloudinary** con circuit breaker y limpieza automática.
- **Configuración obligatoria:** si falta una clave, la API no arranca y dice cuál.

**Stack:** .NET 10 · ASP.NET Core · EF Core 10 · Oracle 19c · FluentValidation · BCrypt · Polly · Cloudinary · xUnit

## Repositorios relacionados

| Repositorio | Para qué |
|---|---|
| [react-dashboard-app](https://github.com/Loza64/react-dashboard-app) | Dashboard en React que consume esta API |
| [docker-containers](https://github.com/Loza64/docker-containers) | Oracle y el **nginx global** (hay que levantarlo antes de dockerizar la API) |

## Inicio rápido

Requisitos: SDK de .NET 10, Oracle en ejecución y `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

**1. Secretos:** clic derecho en `Module.Api` → **Administrar secretos de usuario**.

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

**2. Arrancar:** `dotnet run --project .\Module.Api --launch-profile https`. En `Development` se aplican las migraciones y se crean los roles y el super admin.

**3. Probar:** http://localhost:3500/scalar-api

## Base de datos

![Base de datos](docs/images/database.svg)

## Documentación

| Sección | Contenido |
|---|---|
| [Autenticación y permisos](docs/autenticacion.md) | Sesión, recorrido de una petición, roles y errores |
| [Docker y nginx](docs/docker.md) | Orden de arranque, URLs y cómo enruta el nginx |
| [Archivos](docs/archivos.md) | Subir, usar y limpiar uploads |
| [Configuración](docs/configuracion.md) | Todas las variables |
| [Reglas de negocio](docs/reglas-de-negocio.md) | Reglas completas y códigos de error |
| [Desarrollo](docs/desarrollo.md) | Migraciones, pruebas, CI y paquetes |
| [Producción](docs/produccion.md) | Checklist antes de desplegar |
| [Roadmap](ROADMAP.md) | Pendientes |
