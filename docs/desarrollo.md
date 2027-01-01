# Desarrollo

## Inicializar la solución y ejecutar el backend

Requisitos: SDK de .NET 10, una instancia de Oracle accesible y la configuración local completada (por ejemplo, mediante User Secrets). Ejecuta los comandos desde la raíz del repositorio. La solución `Module.slnx` y sus proyectos ya están incluidos; no necesitas crear una solución nueva.

Restaura las dependencias y compila todos los proyectos:

```powershell
dotnet restore .\Module.slnx
dotnet build .\Module.slnx
```

### Base de datos y migraciones

En `Development` no tienes que correr ningún comando de base de datos: al arrancar, la API aplica sola las migraciones pendientes y siembra los permisos, los roles `SUPER_ADMIN`, `ADMIN` y `USER` y la cuenta super admin. Basta con que Oracle esté disponible y la cadena de conexión configurada.

El único momento en que necesitas un comando es **cuando cambias el modelo** (agregas una entidad, una propiedad o una relación). Ahí generas la migración con `dotnet-ef` y, en el siguiente arranque, la API la aplica:

```powershell
dotnet tool install --global dotnet-ef   # una sola vez
dotnet ef migrations add NombreDelCambio --project .\Module.Infrastructure --startup-project .\Module.Api --output-dir Persistence\Migrations
```

Revisa la migración generada antes de aplicarla a una base con datos. Fuera de `Development` las migraciones no se aplican solas: configura `DATABASE__MIGRATEONSTARTUP=true` o ejecuta `dotnet ef database update` en el despliegue.

- **El nombre debe ser único.** Si ya existe una migración con ese nombre, EF responde `The name '...' is used by an existing migration.` y no genera nada. Usa un nombre nuevo que describa el cambio, por ejemplo `AddRoleLevel`.
- **Si la API falla con `ORA-00904: identificador no válido`**, el modelo tiene una columna que la base todavía no tiene: falta generar la migración de ese cambio.
- **Para deshacer la última migración** antes de subirla, por ejemplo porque la generaste con un error o con el nombre equivocado, detén la API y ejecuta:

```powershell
dotnet ef migrations remove --project .\Module.Infrastructure --startup-project .\Module.Api
```

`remove` borra los archivos de la migración y restaura el snapshot del modelo. Si esa migración ya se aplicó a tu base, primero regresa la base a la migración anterior con `dotnet ef database update NombreDeLaMigracionAnterior` (mismos `--project` y `--startup-project`) y luego ejecuta `remove`. No elimines migraciones que ya subiste al repositorio: si alguien más ya las aplicó, genera una migración nueva que corrija el cambio.

### Arrancar el backend

Con Oracle disponible y la configuración lista, inicia la API desde Visual Studio con el perfil `http` o `https`, o desde la terminal:

```powershell
dotnet run --project .\Module.Api --launch-profile https
```

La API queda en `https://localhost:3600` y `http://localhost:3500`, y abre la documentación en el navegador. Con el perfil **IIS Express** la URL HTTPS es `https://localhost:44360`, porque IIS Express solo tiene certificado de desarrollo en los puertos 44300–44399. Para detenerla, presiona `Ctrl+C`.

## Documentación de la API

En `Development`, la referencia interactiva de la API (Scalar) con todos los endpoints, esquemas, permisos y pruebas en vivo está en:

- **http://localhost:3500/scalar-api** (o `https://localhost:3600/scalar-api`)
- Documento OpenAPI: `http://localhost:3500/openapi/v1.json`

La raíz (`http://localhost:3500/`) redirige a `/scalar-api`, así que llegas a la documentación sin importar cómo arranques la API (Visual Studio, `dotnet run`, `dotnet watch` o Docker con `ASPNETCORE_ENVIRONMENT=Development`). Todas las rutas de la API usan el prefijo `/api`. Fuera de `Development` la documentación no se expone. `Module.Api/Module.Api.http` tiene solicitudes de ejemplo listas para ejecutar desde Visual Studio o VS Code.

## Pruebas

Las pruebas siguen la pirámide de pruebas: la base son pruebas unitarias rápidas y la cima, pocas pruebas de flujo completo.

| Carpeta | Alcance | Qué cubre |
|---|---|---|
| `Unit` | Una clase aislada, sin HTTP | Validadores, hashing, tokens, uploads, errores y configuración obligatoria. |
| `Unit/Services` | Un servicio con SQLite en memoria y dobles de prueba (`Support/UnitTestDoubles.cs`) | Jerarquía y anti-escalamiento (`Actor`, `RoleService`, `UserService`), bloqueo por intentos fallidos y rotación y reuso de refresh tokens (`AuthService`), y caché de permisos (`PermissionService`). |
| `Integration` | La API completa en memoria con `WebApplicationFactory` y SQLite | Endpoints, autorización, formato de errores, cookies y flujos de administración. |

Ninguna suite requiere Oracle. Las pruebas de extremo a extremo con navegador, nginx y Oracle reales están en el dashboard (Playwright). Las pruebas tienen traits xUnit para distinguir casos `positive`, `negative`, `boundary`, `security`, `integration` y `critical-path` (los flujos completos más importantes). Las pruebas de `PermissionService` no corren en paralelo con el resto, porque `InvalidateAll` vacía la caché de todas las instancias.

Ejecuta todas las pruebas:

```powershell
dotnet test Module.Test\Module.Test.csproj
```

Ejecuta solo las pruebas unitarias o de integración:

```powershell
dotnet test Module.Test\Module.Test.csproj --filter "FullyQualifiedName~Module.Test.Unit"
dotnet test Module.Test\Module.Test.csproj --filter "Category=integration"
dotnet test Module.Test\Module.Test.csproj --filter "Category=critical-path"
```

Ejecuta las pruebas definidas en una clase. En .NET, el filtro se aplica por nombre de clase de pruebas, no por ruta del archivo:

```powershell
dotnet test Module.Test\Module.Test.csproj --filter "FullyQualifiedName~AuthenticationRequestValidatorTests"
```

Ejecuta una prueba (método) específica usando su nombre:

```powershell
dotnet test Module.Test\Module.Test.csproj --filter "FullyQualifiedName~RegisterRequestValidator_accepts_valid_registration"
```

### Cobertura de código

Para ver la cobertura en el navegador, el recolector de Microsoft genera un archivo Cobertura y ReportGenerator crea el informe HTML.

Desde la raíz del repositorio, restaura ReportGenerator una sola vez:

```powershell
dotnet tool restore
```

Después, ejecuta las pruebas con cobertura, genera el informe y ábrelo:

```powershell
Remove-Item -Recurse -Force .\TestResults\Coverage -ErrorAction SilentlyContinue
dotnet test .\Module.Test\Module.Test.csproj --collect:"Code Coverage" --settings .\Module.Test\codecoverage.runsettings --results-directory .\TestResults\Coverage
dotnet tool run reportgenerator -- "-reports:.\TestResults\Coverage\**\*.cobertura.xml" "-targetdir:.\TestResults\Coverage\report" "-reporttypes:Html" "-assemblyfilters:+Module.Api;+Module.Application;+Module.Domain;+Module.Infrastructure" "-classfilters:-Program" "-filefilters:-**/obj/**"
Start-Process .\TestResults\Coverage\report\index.html
```

La primera línea elimina resultados de cobertura anteriores para que el informe no mezcle ejecuciones. `-filefilters:-**/obj/**` excluye del informe los archivos generados durante la compilación, que pueden desaparecer antes de que ReportGenerator los lea y provocar avisos en la terminal. El informe HTML muestra el resumen y las líneas cubiertas o pendientes por módulo, clase y archivo. `TestResults` está excluido de Git. En equipos donde Windows Application Control bloquee ReportGenerator, la UI no podrá generarse hasta que TI autorice la herramienta; el archivo Cobertura sí se puede conservar y usar después.

### Crear una biblioteca y enlazar proyectos

Desde la raíz del repositorio, crea una biblioteca .NET con `classlib` y agrégala a la solución existente:

```powershell
dotnet new classlib -n Module.Shared -o .\Module.Shared
dotnet sln .\Module.slnx add .\Module.Shared\Module.Shared.csproj
```

Para que un proyecto existente use esa biblioteca, agrega una referencia desde el proyecto consumidor:

```powershell
dotnet add .\Module.Application\Module.Application.csproj reference .\Module.Shared\Module.Shared.csproj
```

Esto registra un `ProjectReference` en `Module.Application.csproj`. Usa la misma forma para enlazarla desde otro proyecto, cambiando el primer argumento por el `.csproj` consumidor. Mantén las dependencias dirigidas hacia el núcleo: por ejemplo, `Module.Domain` no debe depender de `Module.Api` ni de `Module.Infrastructure`. Después de agregar proyectos o referencias, restaura y compila:

```powershell
dotnet restore .\Module.slnx
dotnet build .\Module.slnx
```

### Instalar paquetes NuGet en un proyecto

Los paquetes NuGet son bibliotecas externas; se agregan al `.csproj` del proyecto que realmente los utiliza. Por ejemplo, para agregar FluentValidation a `Module.Application`:

```powershell
dotnet add .\Module.Application\Module.Application.csproj package FluentValidation
```

Para solicitar una versión específica, agrega `--version`:

```powershell
dotnet add .\Module.Application\Module.Application.csproj package FluentValidation --version 11.11.0
```

Si el paquete solo se necesita en otra biblioteca, cambia la ruta del `.csproj` por la de ese proyecto. No agregues un paquete a todos los proyectos automáticamente; colócalo donde se usa y evita dependencias de infraestructura en `Module.Domain`. Después de instalarlo, restaura y compila la solución:

```powershell
dotnet restore .\Module.slnx
dotnet build .\Module.slnx
```

## Integración continua

`.github/workflows/ci.yml` corre en cada pull request hacia `main`, en cada push a `main` y en cada tag `v*`.

| Paso | Qué revisa |
|---|---|
| Verificar formato | `dotnet format --verify-no-changes`: falla si el código no tiene el formato del proyecto |
| Compilar | `dotnet build` en Release |
| Pruebas | Unitarias e integración; no necesitan Oracle ni secretos (usan SQLite) |
| Vulnerabilidades | `dotnet list package --vulnerable --include-transitive` |
| Imagen de Docker | En un PR solo la construye; en `main` y en los tags la publica en Docker Hub |

Antes de subir, deja el formato como lo espera el CI:

```powershell
dotnet format Module.slnx
```

Para publicar una versión:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

Secretos del repositorio (*Settings → Secrets and variables → Actions*): `DOCKERHUB_USERNAME` y `DOCKERHUB_TOKEN` (un *Personal access token* de Docker Hub con permiso *Read & Write*). Si la imagen va en otra cuenta, define la variable `DOCKERHUB_IMAGE` (por ejemplo `miusuario/mi-api`).

## Paquetes y tecnologías

Las versiones indicadas son las declaradas en los archivos `.csproj` (`*` representa una versión comodín que resuelve NuGet al restaurar). La columna **Biblioteca** identifica el módulo/proyecto en cuyo `.csproj` está declarado cada paquete.

| Paquete NuGet | Versión | Biblioteca (proyecto) | Uso |
|---|---:|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | `10.*` | `Module.Api` | Valida JWT bearer en las solicitudes HTTP. |
| `Microsoft.AspNetCore.OpenApi` | `10.*` | `Module.Api` | Genera el documento OpenAPI en desarrollo. |
| `Microsoft.EntityFrameworkCore.Design` | `10.*` | `Module.Api` | Herramientas de diseño y migraciones de EF Core; dependencia privada de desarrollo (`PrivateAssets=all`). |
| `Scalar.AspNetCore` | `2.18.3` | `Module.Api` | Interfaz interactiva de la documentación OpenAPI en desarrollo (`/scalar-api`). |
| `FluentValidation` | `12.2.0` | `Module.Application` | Define reglas de validación para los contratos de entrada. |
| `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | `Module.Application` | Registra validadores en la inyección de dependencias. |
| `Microsoft.EntityFrameworkCore` | `10.*` | `Module.Application` | Tipos y operaciones de consulta usados por los casos de uso. |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | `10.*` | `Module.Application` | Abstracciones para registrar servicios de aplicación. |
| `Oracle.EntityFrameworkCore` | `10.*` | `Module.Infrastructure` | Proveedor de EF Core para Oracle; configurado con compatibilidad SQL de Oracle 19. |
| `EFCore.NamingConventions` | `10.*` | `Module.Infrastructure` | Configura nombres de tablas y columnas en mayúsculas con guiones bajos. |
| `BCrypt.Net-Next` | `4.2.0` | `Module.Infrastructure` | Genera y verifica hashes de contraseñas. |
| `System.IdentityModel.Tokens.Jwt` | `8.*` | `Module.Infrastructure` | Crea y serializa tokens JWT. |
| `CloudinaryDotNet` | `1.29.3` | `Module.Infrastructure` | Sube y elimina archivos en Cloudinary. |
| `Polly.Core` | `8.7.0` | `Module.Infrastructure` | Estrategias de resiliencia: circuit breaker, timeout y reintentos. |
| `Polly.Extensions` | `8.7.0` | `Module.Infrastructure` | Registra los pipelines en DI (`AddResiliencePipeline`) y emite su telemetría (logs y métricas). |
| `Cronos` | `0.13.0` | `Module.Infrastructure` | Interpreta la expresión cron del job de limpieza de uploads huérfanos. |
| `BlurHashSharp` | `1.3.4` | `Module.Infrastructure` | Calcula el BlurHash a partir de los píxeles (la misma librería que usa Jellyfin; licencia MIT). |
| `SkiaSharp` | `3.119.2` | `Module.Infrastructure` | Decodifica y reduce las imágenes para calcular su BlurHash (licencia MIT). |
| `SkiaSharp.NativeAssets.Linux.NoDependencies` | `3.119.2` | `Module.Infrastructure` | Binarios nativos de SkiaSharp para Linux/Docker sin dependencias del sistema. |

`Module.Domain` no declara paquetes NuGet. Además de los paquetes listados, `Module.Infrastructure` referencia el framework compartido `Microsoft.AspNetCore.App`; no es una dependencia NuGet del proyecto.

[← Volver al README](../README.md)
