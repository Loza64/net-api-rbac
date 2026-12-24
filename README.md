# API de gestión de usuarios, roles y permisos

API REST construida con .NET 10 y Oracle. Implementa autenticación con JWT, administración de usuarios y un modelo de autorización basado en roles y permisos.

## Arquitectura

La solución aplica Clean Architecture para separar las reglas de negocio, los casos de uso, la infraestructura y el transporte HTTP. Las dependencias apuntan hacia el núcleo: `Domain` no depende de los demás módulos; `Application` depende de `Domain`; `Infrastructure` implementa las abstracciones de `Application`; `Api` es el punto de entrada y conecta los módulos.

```text
Module.Api
  ├── Module.Application
  │     └── Module.Domain
  └── Module.Infrastructure
        ├── Module.Application
        └── Module.Domain
```

| Proyecto | Responsabilidad |
|---|---|
| `Module.Domain` | Entidades (`User`, `Role`, `Permission`, `RefreshToken`, `Upload`), entidades base y constantes para roles y permisos. No contiene referencias a paquetes NuGet. |
| `Module.Application` | Casos de uso y servicios de autenticación, perfiles, usuarios, roles y catálogo de permisos; contratos/DTOs; validadores; mapeos; paginación; e interfaces que abstraen persistencia, tokens, contraseñas y caché de permisos. |
| `Module.Infrastructure` | Persistencia con Entity Framework Core y Oracle, configuración del modelo, implementaciones de hashing/tokens/permisos y siembra inicial de datos. |
| `Module.Api` | Aplicación ASP.NET Core: controladores, autenticación JWT, autorización por permisos, filtro de validación, manejo de errores, OpenAPI y configuración de inicio. |
| `Module.Test` | Pruebas unitarias de validaciones, tokens, contraseñas y servicios (jerarquía, refresh tokens, caché de permisos), e integración HTTP de los flujos de autenticación y administración. |

Los controladores delegan en los servicios de `Application`. Estos usan interfaces del módulo, no dependen directamente de Oracle. `IApplicationDbContext` expone el acceso a entidades y `IUnitOfWork` centraliza `SaveChangesAsync` y permite ejecutar operaciones de varios pasos en una transacción. `AppDbContext` implementa ambas interfaces y se registra con el mismo ciclo de vida scoped para que cada operación comparta una única unidad de trabajo. `Infrastructure` proporciona las implementaciones y `Api` registra ambos módulos al iniciar la aplicación.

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

#### Instalar paquetes NuGet en un proyecto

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

## Reglas de negocio

### Autenticación y cuentas

- El registro público crea cuentas con el rol `USER`, cuyo único permiso por defecto es `uploads.create` (para subir su foto de perfil); no permite seleccionar otro rol. Un administrador puede cambiar el rol del usuario después.
- El email y el nombre de usuario se normalizan quitando espacios externos y convirtiéndolos a minúsculas. Ambos deben ser únicos entre registros activos, y se puede iniciar sesión con cualquiera de los dos.
- El nombre de usuario tiene entre 3 y 50 caracteres y admite letras, números, `_`, `.` y `-`. El email debe ser válido y tener como máximo 255 caracteres.
- Las contraseñas deben tener entre 8 y 72 caracteres e incluir al menos una mayúscula, una minúscula y un número. Se almacenan como hash BCrypt, nunca como texto sin procesar.
- Las cuentas bloqueadas y las cuentas cuyo rol está inactivo no pueden autenticarse.
- El token de acceso JWT dura lo que indique `JWT__ACCESSTOKENMINUTES` (recomendado: 15 minutos) y el refresh token lo que indique `JWT__REFRESHTOKENDAYS` (recomendado: 7 días). El refresh token se guarda en la base de datos como hash SHA-256 y se rota al utilizarlo.
- Los refresh tokens pertenecen a una familia. Cerrar sesión revoca la familia; reutilizar un token usado o revocado también revoca los tokens activos de esa familia.
- **El refresh token viaja solo en una cookie**, nunca en el cuerpo de las respuestas. Login y registro responden `{ "token": "...", "data": { ...perfil } }`, refresh responde solo `{ "token": "..." }` (el perfil se pide con `GET /api/auth/profile`), y los tres envían la cookie `rbac_refresh` con `HttpOnly` (JavaScript no puede leerla), `Secure`, `SameSite=Strict` y `Path=/api/auth` (el navegador solo la manda a los endpoints de sesión). `POST /api/auth/refresh` y `POST /api/auth/logout` no reciben cuerpo: leen la cookie. Si el refresh falla o se cierra la sesión, la API borra la cookie.
- El access token es de corta duración y el cliente debe guardarlo **solo en memoria**. Si se recarga la página, el cliente llama a `/api/auth/refresh` y recupera la sesión con la cookie. Así, un script inyectado en la página (XSS) no puede robar el refresh token.
- Para que la cookie `SameSite=Strict` funcione, el frontend y la API deben estar en el mismo sitio. En Docker, el dashboard llama a la API por su mismo origen (`http://react-dashboard.localhost/api/...`) a través del nginx global. En desarrollo, `http://localhost:5173` y `http://localhost:3500` también son el mismo sitio. CORS permite credenciales (`AllowCredentials`) solo para los orígenes configurados.
- `PATCH /api/auth/profile/password` recibe `currentPassword`, `newPassword` y `confirmNewPassword`; la nueva debe ser distinta de la actual. Cambiar la contraseña revoca todas las sesiones de la cuenta. Aplica también al super admin, que cambia su contraseña, usuario y email desde su perfil como cualquier otra cuenta.
- Login y registro aplican un límite de 10 solicitudes por minuto por IP, contra la fuerza bruta. Refresh y logout tienen su propio límite de 60 por minuto por IP: el dashboard llama a refresh en cada carga de página para recuperar la sesión, y adivinar un refresh token aleatorio de 64 bytes es inviable, así que no necesitan el límite estricto.
- Tras 5 intentos fallidos de inicio de sesión, la cuenta se bloquea 15 minutos, aunque los intentos vengan de IPs distintas. Durante el bloqueo, incluso la contraseña correcta recibe el mismo error genérico. Un inicio de sesión correcto reinicia el contador.
- El inicio de sesión responde igual (mismo mensaje y tiempo similar) si el usuario no existe o si la contraseña es incorrecta, para no revelar qué cuentas están registradas.

### Roles y permisos

- Cada permiso se identifica por una clave, por ejemplo `users.read` o `roles.manage`. Los permisos conocidos se mantienen en el catálogo del código y se sincronizan con la base de datos al iniciar.
- `SUPER_ADMIN` es un rol reservado, activo y protegido. Recibe todos los permisos conocidos, incluidos los agregados al catálogo posteriormente. No se puede modificar ni eliminar y no se puede asignar desde la API.
- `ADMIN` y `USER` son roles base: se crean al iniciar y no pueden renombrarse ni eliminarse. `ADMIN` nace sin permisos y `USER` solo con `uploads.create`; esos permisos iniciales se asignan únicamente al crear el rol, así que los cambios del super admin se respetan. `USER` es el rol del registro público, así que no conviene asignarle permisos de administración; `ADMIN` puede recibir los permisos que el super admin decida.
- Los demás roles pueden crearse, activarse/desactivarse y recibir un conjunto completo de permisos mediante `PUT /api/roles/{id}/permissions`.
- No se puede eliminar un rol que tenga usuarios asignados. Tampoco se puede crear otro rol con el nombre reservado `SUPER_ADMIN`.
- La autorización de los endpoints protegidos consulta los permisos asociados al rol del usuario. Los permisos se almacenan en caché durante un máximo de dos minutos; los cambios de roles, permisos o usuarios invalidan esa caché.
- Todo endpoint exige por defecto una sesión válida de un usuario activo: sin bloqueo y con su rol activo. Esto incluye los que solo llevan `[Authorize]`, como el perfil, y los que no declaran ningún atributo. Los públicos lo indican con `[AllowAnonymous]`. Bloquear a un usuario o desactivar su rol le corta el acceso de inmediato, aunque su access token siga vigente.
- La caché de permisos y su invalidación viven en la memoria del proceso. Con una sola instancia de la API, los cambios aplican al instante; si se ejecutan varias instancias, las demás tardan hasta dos minutos en enterarse, hasta que la caché se lleve a un almacenamiento compartido como Redis.

### Jerarquía de roles

Cada rol tiene un nivel numérico (`level`). A mayor nivel, más autoridad. Los permisos deciden **qué** acciones puede hacer un usuario; el nivel decide **sobre quién** puede hacerlas.

| Rol | Nivel |
|---|---|
| `SUPER_ADMIN` | 100, fijo |
| `ADMIN` | 50, fijo |
| `USER` | 0, fijo |
| Roles creados | De 0 a 99, elegido al crearlos; 0 si no se envía `level` |

- Los niveles de los roles base no se pueden cambiar y se restablecen al iniciar la API.
- Solo se gestionan roles y usuarios de un nivel **inferior** al propio: crear, editar, bloquear, eliminar, restaurar y asignar permisos. Un rol del mismo nivel es un par y no se puede tocar, así que nadie modifica su propio rol.
- Al crear un usuario o cambiarle el rol, el rol asignado debe tener un nivel inferior al de quien hace la petición y **solo permisos que esa persona ya tiene**. Así nadie obtiene permisos de forma indirecta, por ejemplo creando una cuenta con un rol más poderoso e iniciando sesión con ella. Editar otros datos de un usuario sin cambiarle el rol no exige tener sus permisos.
- Nadie otorga permisos que no tiene: al crear o editar un rol solo se pueden agregar permisos que el usuario actual ya posee. Quitar permisos sí está permitido.
- Las violaciones de la jerarquía responden `403 Forbidden` con un mensaje que indica la regla incumplida.
- `GET /api/roles` acepta `Sort=level` o `Sort=level,desc`.

### Administración y persistencia

- Nadie modifica su propio usuario desde `/api/users` (responde `403`); los datos propios se cambian en `/api/auth/profile`.
- La cuenta super admin es intocable desde la administración: no se puede editar, bloquear, eliminar ni restaurar (responde `409`). Sus datos se cambian desde su perfil.
- El borrado de usuarios y roles es lógico: se registra `DeletedAt` y las consultas normales excluyen los registros eliminados.
- Bloquear o eliminar un usuario revoca sus refresh tokens activos.
- Las respuestas de la API serializan las fechas en UTC con formato ISO 8601 y sufijo `Z`.
- Todos los errores se devuelven en JSON con el mismo formato. Ver [Formato de errores](#formato-de-errores).

### Formato de errores

Cualquier respuesta de error de la API, venga de un middleware de ASP.NET Core o del código de negocio, usa este cuerpo:

```json
{ "status": 403, "message": "No tienes el permiso requerido: users.manage.", "traceId": "0HN8..." }
```

- `message` es un texto, un arreglo de textos o, en errores de validación, un objeto con un mensaje por campo: `{ "email": "El email no es válido." }`.
- `traceId` identifica la petición en los logs. Sirve para encontrar el error exacto cuando alguien lo reporta.
- `detail` solo aparece en `Development` y solo en errores inesperados: incluye el tipo y el mensaje de cada excepción y el stack trace. **Fuera de `Development` nunca se envían** mensajes de Oracle, nombres de tablas o columnas, rutas ni stack traces; quedan solo en el log del servidor.

| Código | Cuándo | Origen |
|---|---|---|
| `400` | Validación, JSON mal formado, reglas de contenido (tipo de archivo) | `ValidationFilter`, `FieldErrors`, `AppException` |
| `401` | Sin token, token inválido o expirado; credenciales incorrectas | `JwtBearerEvents.OnChallenge`, `AuthService` |
| `403` | Falta un permiso (indica cuál), usuario bloqueado o rol inactivo, regla de jerarquía | `JsonAuthorizationResultHandler`, `AppException` |
| `404` | Recurso o ruta inexistente | `AppException`, `UseStatusCodePages` |
| `405` | Método HTTP no admitido en la ruta | `UseStatusCodePages` |
| `409` | Conflictos de negocio, registro modificado por otra operación, violación de restricciones de la base | `AppException`, `DbUpdateConcurrencyException`, `DbUpdateException` |
| `413` | Cuerpo de la solicitud mayor al límite | `BadHttpRequestException` |
| `415` | `Content-Type` no soportado | `UseStatusCodePages` |
| `429` | Límite de peticiones superado; incluye el encabezado `Retry-After` | `RateLimiterOptions.OnRejected` |
| `499` | El cliente canceló la petición; no se envía cuerpo y se registra como información | `GlobalExceptionHandler` |
| `500` | Error inesperado: siempre `"Error interno"` | `GlobalExceptionHandler` |
| `501` | Funcionalidad no implementada | `NotImplementedException` |
| `503` | Base de datos no disponible (error transitorio) o servicio externo caído (circuit breaker de Cloudinary) | `DbException.IsTransient`, `RetryLimitExceededException`, `AppException` |
| `504` | Tiempo de espera agotado | `TimeoutException` |

Los servicios de `Application` no devuelven códigos HTTP: lanzan `AppException` con un mensaje para el usuario y `GlobalExceptionHandler` la traduce. Los errores inesperados (500 y 503) se registran como error, los errores del cliente que no son `AppException` (413, 409 de base de datos) como advertencia, y las `AppException` no se registran porque son respuestas esperadas.

### Archivos y fotos de perfil

- Los archivos se guardan en Cloudinary y sus metadatos en la tabla `UPLOADS`. Se aceptan imágenes, videos y PDF (hasta 100 MB por solicitud y 10 archivos en `/api/uploads/many`). Las etiquetas (`tags`) se envían como lista o separadas por coma; si no se envían, se usa `general`.
- Los PDF se validan por contenido, no solo por `Content-Type`: deben empezar con `%PDF-` o se responde `400`. Las imágenes y los videos los valida Cloudinary al procesarlos.
- Las subidas (`POST /api/uploads` y `/api/uploads/many`) tienen un límite de 20 peticiones por minuto por usuario; al superarlo se responde `429`.
- A las imágenes se les pide a Cloudinary `phash`, colores, rostros y una variante de 400×400 (`eager`).
- Cada imagen trae dos campos para mostrar una versión borrosa mientras carga la real:
  - `blurhash`: texto corto (unos 30 caracteres) que la API calcula al subir la imagen (SkiaSharp la reduce a 32 px y la librería `BlurHashSharp` aplica el algoritmo de Wolt) y guarda en la tabla. El front lo decodifica al instante, sin peticiones extra (`react-blurhash`, `angular-blurhash`, `blurhash`...). Si la imagen no se puede procesar (por ejemplo un SVG) o declara más de 25 megapíxeles, queda en `null`: la imagen se decodifica ya reducida cuando el formato lo permite (JPEG) y nunca se decodifica una imagen más grande que ese límite, para que un archivo pequeño con dimensiones enormes no agote la memoria.
  - `placeholderUrl`: URL de Cloudinary de una versión diminuta y desenfocada (`w_40,e_blur:1000,q_auto:low,f_auto`). No se guarda: se arma a partir de `SecureUrl`, así que funciona también con imágenes subidas antes. Sirve con un simple `<img>`.
  - Para videos y PDF ambos campos son `null`.
- Los archivos funcionan como una **librería reutilizable** (al estilo de la Media Library de Strapi): primero se sube el archivo a `POST /api/uploads`, que devuelve su `id`, y después cualquier entidad lo referencia mandando solo ese id. **Un mismo archivo puede estar en varias entidades a la vez.**
- Cada archivo guarda quién lo subió (`UploadedById`).
- Un archivo está **en uso** si alguna entidad lo referencia. `EfUploadUsage` lo detecta solo, leyendo del modelo de EF Core todas las claves foráneas que apuntan a `UPLOADS` (columnas como `USERS.PHOTO_ID` o tablas intermedias). Un módulo nuevo queda cubierto con solo declarar la relación.
- `DELETE /api/uploads/{id}` responde `409` si el archivo está en uso: primero hay que quitarlo de las entidades que lo usan. El borrado de la fila y del archivo en Cloudinary va en una transacción: si Cloudinary falla, la fila no se borra.
- El job `orphan-uploads-cleanup` (cada 15 minutos con el cron recomendado) elimina los archivos que **ninguna entidad referencia** y tienen más de 30 minutos (el margen para subir el archivo y luego guardar la entidad). Las corridas no se solapan y un fallo en un archivo no detiene los demás.
- Reemplazar un archivo en una entidad (por ejemplo, cambiar la foto de perfil) **no borra el anterior**, porque podría usarse en otro lado. Si queda sin uso, lo limpia el job.
- Cada usuario cambia su propia foto en dos pasos: sube la imagen con `POST /api/uploads` y la asigna con `PUT /api/auth/profile/photo` enviando `{ "id": 5 }` (o junto al resto del perfil en `PATCH /api/auth/profile` como `{ "photo": { "id": 5 } }`). `DELETE /api/auth/profile/photo` la quita: la foto es opcional y queda en `null`, y el archivo sigue en la librería hasta que el job de huérfanos lo limpie. En autoservicio solo puede usar imágenes que subió él mismo. El rol `USER` nace con `uploads.create` para esto; ver o borrar los archivos de todos sigue requiriendo `uploads.read` y `uploads.delete`.
- Desde la administración, la foto de un usuario se asigna con `{ "photo": { "id": 5 } }` al crear o actualizar el usuario, con cualquier imagen de la librería.
- Las llamadas a Cloudinary pasan por un circuit breaker con timeout (Polly). Si Cloudinary falla repetidamente, el circuito se abre y la API responde `503` sin esperar hasta que vuelva a probar. Los errores del cliente (por ejemplo, un archivo inválido) no abren el circuito. Las subidas usan su propio timeout (`CIRCUITBREAKER__UPLOADTIMEOUTMS`, recomendado 90 s) para que un archivo grande no se corte ni abra el circuito para todos; el borrado usa `CIRCUITBREAKER__TIMEOUTMS`. El estado se consulta en `GET /api/health/circuit-breakers`, que requiere el permiso `system.read`. Para monitoreo externo (Docker, nginx, un balanceador) existe `GET /health`, público, que solo responde `Healthy` o `Unhealthy` sin exponer detalles internos.

### Usar archivos en un módulo nuevo (productos, expedientes, categorías...)

1. **Relación en la entidad.** Una imagen: `public long? ImageId` + `public Upload? Image`, configurada con `HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageId).OnDelete(DeleteBehavior.SetNull)` (`WithMany`, no `WithOne`, para que el archivo se pueda compartir). Varios archivos (galería, adjuntos de un expediente): una entidad intermedia (`ProductImage`, `RecordFile`) con `OnDelete(DeleteBehavior.Cascade)` hacia `Upload`.
2. **El contrato recibe ids**, no archivos: `IdRequest? Image` o `IReadOnlyList<IdRequest> Files`. El cliente sube primero a `POST /api/uploads` y luego crea o actualiza la entidad con los ids.
3. **Valida cada archivo con `GetForAttachAsync`** antes de guardar:

   ```csharp
   product.Image = await uploads.GetForAttachAsync(
       request.Image.Id,
       new UploadAttachOptions(ResourceTypes: UploadAttachOptions.Images), // OwnerId: userId en autoservicio
       ct);
   product.ImageId = product.Image.Id;
   db.Products.Add(product);
   await unitOfWork.SaveChangesAsync(ct);
   ```

   `GetForAttachAsync` valida que exista, el tipo y (si pasas `OwnerId`) quién lo subió. No reserva el archivo: el mismo puede usarse en otras entidades.
4. **Al reemplazar o quitar un archivo** no lo borres a mano: si nadie más lo usa, el job lo elimina.

## Paquetes y tecnologías

Las versiones indicadas son las declaradas en los archivos `.csproj` (`*` representa una versión comodín que resuelve NuGet al restaurar). La columna **Biblioteca** identifica el módulo/proyecto en cuyo `.csproj` está declarado cada paquete.

| Paquete NuGet | Versión | Biblioteca (proyecto) | Uso |
|---|---:|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | `10.*` | `Module.Api` | Valida JWT bearer en las solicitudes HTTP. |
| `Microsoft.AspNetCore.OpenApi` | `10.*` | `Module.Api` | Genera el documento OpenAPI en desarrollo. |
| `Microsoft.EntityFrameworkCore.Design` | `10.*` | `Module.Api` | Herramientas de diseño y migraciones de EF Core; dependencia privada de desarrollo (`PrivateAssets=all`). |
| `Scalar.AspNetCore` | `2.18.3` | `Module.Api` | Interfaz interactiva de la documentación OpenAPI en desarrollo (`/scalar-api`). |
| `FluentValidation` | `11.*` | `Module.Application` | Define reglas de validación para los contratos de entrada. |
| `FluentValidation.DependencyInjectionExtensions` | `11.*` | `Module.Application` | Registra validadores en la inyección de dependencias. |
| `Microsoft.EntityFrameworkCore` | `10.*` | `Module.Application` | Tipos y operaciones de consulta usados por los casos de uso. |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | `10.*` | `Module.Application` | Abstracciones para registrar servicios de aplicación. |
| `Oracle.EntityFrameworkCore` | `10.*` | `Module.Infrastructure` | Proveedor de EF Core para Oracle; configurado con compatibilidad SQL de Oracle 19. |
| `EFCore.NamingConventions` | `10.*` | `Module.Infrastructure` | Configura nombres de tablas y columnas en mayúsculas con guiones bajos. |
| `BCrypt.Net-Next` | `4.0.3` | `Module.Infrastructure` | Genera y verifica hashes de contraseñas. |
| `System.IdentityModel.Tokens.Jwt` | `8.*` | `Module.Infrastructure` | Crea y serializa tokens JWT. |
| `CloudinaryDotNet` | `1.29.3` | `Module.Infrastructure` | Sube y elimina archivos en Cloudinary. |
| `Polly.Core` | `8.7.0` | `Module.Infrastructure` | Circuit breaker y timeout para las llamadas a Cloudinary. |
| `Cronos` | `0.13.0` | `Module.Infrastructure` | Interpreta la expresión cron del job de limpieza de uploads huérfanos. |
| `BlurHashSharp` | `1.3.4` | `Module.Infrastructure` | Calcula el BlurHash a partir de los píxeles (la misma librería que usa Jellyfin; licencia MIT). |
| `SkiaSharp` | `3.119.2` | `Module.Infrastructure` | Decodifica y reduce las imágenes para calcular su BlurHash (licencia MIT). |
| `SkiaSharp.NativeAssets.Linux.NoDependencies` | `3.119.2` | `Module.Infrastructure` | Binarios nativos de SkiaSharp para Linux/Docker sin dependencias del sistema. |

`Module.Domain` no declara paquetes NuGet. Además de los paquetes listados, `Module.Infrastructure` referencia el framework compartido `Microsoft.AspNetCore.App`; no es una dependencia NuGet del proyecto.

## Configuración

En desarrollo local, `Module.Api\Properties\launchSettings.json` define los perfiles `http` y `https`, ambos en el puerto predeterminado `3500`; selecciona uno desde Visual Studio. La aplicación carga User Secrets automáticamente en `Development`. User Secrets se usa para credenciales y otros valores privados, no para el puerto.

En Docker Compose, el archivo `.env` define las variables del contenedor y Compose las inyecta; la aplicación no lee `.env` directamente. El puerto de Docker está fijado en `3500` en `compose.yaml` y no se configura desde `.env`. En variables de entorno, `__` representa `:`; por ejemplo, `CONNECTIONSTRINGS__DEFAULT` equivale a `ConnectionStrings:Default`.

**Toda la configuración es obligatoria y ninguna clase tiene valores por defecto en el código.** Al arrancar, la API comprueba que cada clave exista y no esté vacía; si falta alguna, no arranca y el error lista todas las que faltan, por ejemplo:

```text
Falta configuración obligatoria: Jwt:Key, Cloudinary:ApiSecret. Defínela en User Secrets (desarrollo) o como variable de entorno, por ejemplo JWT__KEY.
```

Los valores se toman de tres lugares, en este orden (cada uno reemplaza al anterior):

| Fuente | Qué contiene |
|---|---|
| `Module.Api/appsettings.json` | **Todas las claves**, visibles en un solo archivo. Las que no son secretas llevan su valor recomendado; las secretas (`ConnectionStrings:Default`, `Jwt:Key`, `SuperAdmin:Email`, `SuperAdmin:Password` y las credenciales de Cloudinary) están **vacías** a propósito |
| User Secrets (solo en `Development`) | Los secretos para correr la API desde Visual Studio |
| Variables de entorno (`.env` en Docker) | Los secretos del contenedor y cualquier valor que quieras cambiar |

Así, lo que corre es exactamente lo que se ve en `appsettings.json` más lo que definas encima, y un secreto que olvides no queda en blanco en silencio: la API se niega a arrancar. Para cambiar un valor no secreto (por ejemplo, la duración del token), sobrescríbelo en User Secrets o en `.env`; no hace falta tocar `appsettings.json`.

#### Base de datos, JWT y super admin

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `CONNECTIONSTRINGS__DEFAULT` | `User Id=RBAC-NET;Password=...;Data Source=some-oracle:1521/ORCLCDB` | Conexión a Oracle. Host `some-oracle` en Docker y `localhost` fuera de Docker. |
| `JWT__ISSUER` | `rbac-api` | Emisor que se valida en el JWT. |
| `JWT__AUDIENCE` | `rbac-clients` | Audiencia que se valida en el JWT. |
| `JWT__KEY` | Aleatorio, 32 caracteres o más | Clave de firma del JWT. Secreta. |
| `JWT__ACCESSTOKENMINUTES` | `15` | Duración del access token (1 a 1440). |
| `JWT__REFRESHTOKENDAYS` | `7` | Duración del refresh token y de su cookie (1 a 90). |
| `SUPERADMIN__EMAIL` | Tu email | Email de inicio de sesión del super admin. |
| `SUPERADMIN__PASSWORD` | 8 a 72 caracteres con mayúscula, minúscula y número | Contraseña inicial del super admin; solo se usa al crearlo. |
| `SUPERADMIN__USERNAME` | `superadmin` | Nombre de usuario (3 a 50: letras, números, `_ . -`). |
| `SUPERADMIN__NAME` | `Super` | Nombre. |
| `SUPERADMIN__SURNAME` | `Admin` | Apellido. |

#### HTTP: CORS, proxy y cookie de sesión

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `CORS__ALLOWEDORIGINS__0` | `http://localhost:5173` | Origen permitido; agrega `__1`, `__2`... por cada frontend. Se exige al menos uno. |
| `FORWARDEDHEADERS__KNOWNNETWORKS__0` | `172.30.0.0/16` | Red de confianza (CIDR) cuyo `X-Forwarded-For` se acepta como IP real del cliente; en Docker, la de `proxy_network`. Se exige al menos una red o un proxy. |
| `FORWARDEDHEADERS__KNOWNPROXIES__0` | — | Alternativa: IP concreta de un proxy de confianza. Basta con definir redes o proxies. |
| `AUTH__REFRESHCOOKIE__NAME` | `rbac_refresh` | Nombre de la cookie del refresh token. |
| `AUTH__REFRESHCOOKIE__PATH` | `/api/auth` | Ruta a la que el navegador envía la cookie. |
| `AUTH__REFRESHCOOKIE__SECURE` | `true` | Exige HTTPS; los navegadores la aceptan también en `http://localhost` y `http://*.localhost`. |
| `AUTH__REFRESHCOOKIE__SAMESITE` | `Strict` | `Lax` o `None` (este último exige `Secure`) solo si el frontend vive en otro sitio. |

#### Cloudinary y circuit breaker

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `CLOUDINARY__CLOUDNAME` | El de tu cuenta | Credenciales de Cloudinary (panel → Settings → API Keys). |
| `CLOUDINARY__APIKEY` | El de tu cuenta | |
| `CLOUDINARY__APISECRET` | El de tu cuenta | Secreto. |
| `CLOUDINARY__FOLDER` | `net-web-api` | Carpeta donde se guardan los archivos. |
| `CIRCUITBREAKER__TIMEOUTMS` | `8000` | Tiempo máximo de cada llamada a Cloudinary (borrado), en ms. |
| `CIRCUITBREAKER__UPLOADTIMEOUTMS` | `90000` | Tiempo máximo de cada subida; debe alcanzar para 100 MB. |
| `CIRCUITBREAKER__ERRORTHRESHOLDPERCENTAGE` | `50` | Porcentaje de fallos que abre el circuito. |
| `CIRCUITBREAKER__RESETTIMEOUTMS` | `15000` | Tiempo que el circuito queda abierto antes de volver a probar. |
| `CIRCUITBREAKER__VOLUMETHRESHOLD` | `5` | Mínimo de llamadas en la ventana para poder abrir el circuito. |
| `CIRCUITBREAKER__SAMPLINGDURATIONMS` | `10000` | Ventana de muestreo de fallos. |

#### Jobs en segundo plano

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `JOBS__ORPHANUPLOADSCLEANUP__ENABLED` | `true` | Activa la limpieza de uploads huérfanos. |
| `JOBS__ORPHANUPLOADSCLEANUP__CRON` | `*/15 * * * *` | Cada cuánto corre (cron, UTC). |
| `JOBS__ORPHANUPLOADSCLEANUP__MINAGEMINUTES` | `30` | Antigüedad mínima de un upload huérfano para borrarlo. |
| `JOBS__REFRESHTOKENSCLEANUP__ENABLED` | `true` | Activa la limpieza de refresh tokens de sesiones terminadas. |
| `JOBS__REFRESHTOKENSCLEANUP__CRON` | `17 3 * * *` | Una vez al día, 03:17 UTC. |

#### Opcional

| Variable | Valor | Descripción |
|---|---|---|
| `DATABASE__MIGRATEONSTARTUP` | `false` si no se define | Aplica migraciones al iniciar fuera de Development. Es un interruptor de despliegue, no un ajuste de la aplicación. |
| `ASPNETCORE_ENVIRONMENT` | `Production` si no se define | Entorno de .NET; `Development` activa Scalar, User Secrets y el detalle de errores. |

No guardes secretos reales en el repositorio; usa User Secrets localmente y variables de entorno o un gestor de secretos en despliegues.

Para vaciar todos los secretos locales del proyecto o verificar los que quedan:

```powershell
dotnet user-secrets clear --project .\Module.Api
dotnet user-secrets list --project .\Module.Api
```

### Configurar User Secrets para desarrollo local

`Module.Api` ya tiene configurado un `UserSecretsId`. Usa `localhost` en la conexión Oracle porque la API se ejecuta directamente en tu máquina.

Solo hace falta definir los **secretos**: el resto ya está en `appsettings.json`. En Visual Studio, clic derecho en `Module.Api` → **Administrar secretos de usuario**, y pega:

```json
{
  "ConnectionStrings:Default": "User Id=RBAC-NET;Password=CAMBIA_ESTE_VALOR;Data Source=localhost:1521/ORCLCDB",
  "Jwt:Key": "REEMPLAZA_POR_UNA_CLAVE_ALEATORIA_DE_AL_MENOS_32_CARACTERES",
  "SuperAdmin:Email": "admin@example.com",
  "SuperAdmin:Password": "REEMPLAZA_POR_UNA_CONTRASENA_SEGURA",
  "Cloudinary:CloudName": "CAMBIA_ESTE_VALOR",
  "Cloudinary:ApiKey": "CAMBIA_ESTE_VALOR",
  "Cloudinary:ApiSecret": "CAMBIA_ESTE_VALOR"
}
```

Agrega además cualquier clave de `appsettings.json` cuyo valor quieras cambiar en tu máquina, por ejemplo `"SuperAdmin:Username": "loza.dev"` o un segundo origen de CORS (`"Cors:AllowedOrigins:1": "http://localhost:4200"`). También puedes cargar cada clave con `dotnet user-secrets set "Clave" "valor" --project .\Module.Api`.

Reemplaza los valores de ejemplo por los de tu entorno. El host de Oracle es `localhost` cuando ejecutas la API directamente en tu máquina; en Docker se usa el nombre del contenedor Oracle (`some-oracle`). El puerto no se configura en User Secrets: los perfiles locales están definidos en `launchSettings.json` (`http` en `3500`, `https` en `3600` y `3500`). Cambia allí el `applicationUrl` si necesitas otro puerto local.

Para CORS, agrega **un comando por cada dominio/origen**, usando índices consecutivos (`:0`, `:1`, `:2`, etc.). Incluye `https://` (o `http://` en desarrollo local) y el puerto si lo hay. User Secrets se almacena fuera del repositorio y se carga en el entorno `Development`. No publiques credenciales ni claves reales en el README u otros archivos versionados.

### CORS

Los orígenes permitidos se configuran mediante User Secrets en desarrollo local con la clave `Cors:AllowedOrigins`. Puedes autorizar **más de un dominio** añadiendo una entrada por índice:

```powershell
dotnet user-secrets set "Cors:AllowedOrigins:0" "https://app.example.com" --project .\Module.Api
dotnet user-secrets set "Cors:AllowedOrigins:1" "https://admin.example.com" --project .\Module.Api
```

Para permitir un tercer dominio, agrega `Cors:AllowedOrigins:2` y continúa con índices consecutivos. Usa el origen exacto, incluyendo esquema y puerto cuando aplique. Para producción, configura la misma lista en el gestor de configuración/secretos del entorno desplegado. No se habilitan credenciales de navegador ni se permite cualquier origen.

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

## Cuenta super admin

Al iniciar, el seeder garantiza que exista el rol `SUPER_ADMIN` con todos los permisos del catálogo y comprueba si hay **algún usuario con ese rol**:

- **Si no hay ninguno**, crea la cuenta con `SUPERADMIN__EMAIL`, `SUPERADMIN__PASSWORD`, `SUPERADMIN__USERNAME`, `SUPERADMIN__NAME` y `SUPERADMIN__SURNAME`. Si el email o el username ya los usa otra cuenta, el inicio falla con un mensaje que indica cuál cambiar.
- **Si ya existe**, no lo modifica. La configuración solo sirve para crearlo la primera vez; después, el super admin cambia su contraseña, usuario y email desde su perfil (`PATCH /api/auth/profile` y `PATCH /api/auth/profile/password`).

Por eso cambiar `SUPERADMIN__PASSWORD` o `SUPERADMIN__EMAIL` después del primer arranque no tiene efecto, y nunca se crea un segundo super admin aunque cambie el email configurado. Si pierdes el acceso a la cuenta, hay que recuperarla directamente en la base de datos: por ejemplo, quitándole el rol `SUPER_ADMIN` a esa cuenta para que el siguiente arranque cree una nueva con la configuración.

## Documentación de la API

En `Development`, la referencia interactiva de la API (Scalar) con todos los endpoints, esquemas, permisos y pruebas en vivo está en:

- **http://localhost:3500/scalar-api** (o `https://localhost:3600/scalar-api`)
- Documento OpenAPI: `http://localhost:3500/openapi/v1.json`

La raíz (`http://localhost:3500/`) redirige a `/scalar-api`, así que llegas a la documentación sin importar cómo arranques la API (Visual Studio, `dotnet run`, `dotnet watch` o Docker con `ASPNETCORE_ENVIRONMENT=Development`). Todas las rutas de la API usan el prefijo `/api`. Fuera de `Development` la documentación no se expone. `Module.Api/Module.Api.http` tiene solicitudes de ejemplo listas para ejecutar desde Visual Studio o VS Code.

## Docker

La API usa un Dockerfile multi-stage: compila con el SDK oficial de .NET 10 y publica solo los artefactos necesarios en la imagen oficial de ASP.NET Core. El contenedor final corre como usuario no root. Docker Compose construye e inicia la API; Oracle sigue siendo el servicio independiente definido en [su Compose](https://github.com/Loza64/docker-containers/blob/main/database/oracle/docker-compose.yaml).

### Iniciar la API junto a Oracle

Primero inicia Oracle y asegúrate de que el contenedor esté conectado a la red Docker `oracle_network`. La API ejecutada directamente en tu máquina usa User Secrets y el host `localhost`; la API en Compose debe usar el nombre del contenedor Oracle (`some-oracle`) porque `localhost` dentro de la API apunta al propio contenedor.

Compose lee todas las variables de la aplicación desde un solo archivo `.env` en la raíz del proyecto. Para generar una plantilla, copia `.env.example` como `.env` y edita los valores:

```powershell
Copy-Item .env.example .env
notepad .env
```

El archivo `.env` debe incluir `ASPNETCORE_ENVIRONMENT=Production`, la conexión Oracle, JWT, credenciales del super admin y los orígenes CORS. La API escucha en el puerto `3500` dentro de Docker y se expone a través del nginx global en `http://api-rbac.localhost`; no hace falta definir el puerto en `.env`. La cadena de conexión dentro de Docker debe usar el hostname `some-oracle`, el puerto `1521` y el servicio `ORCLCDB`; `localhost` apuntaría al contenedor de la API, no a Oracle. Oracle debe estar conectado a la red externa `oracle_network` y el nginx global debe haber creado `proxy_network`.

No subas `.env` al repositorio: `.gitignore` ya lo excluye. Copia el archivo al servidor de forma segura o créalo allí y limita su acceso. En una plataforma con gestor de secretos, protégelo o inyecta el archivo en el servidor en lugar de versionarlo.

```powershell
docker compose config -q
docker compose up --build -d
docker compose logs -f app
```

La imagen escucha en el puerto `3500` (`ASPNETCORE_HTTP_PORTS`), pero ese puerto no se publica: solo el nginx global lo alcanza por `proxy_network`. En local, Visual Studio ofrece los perfiles `http` (`3500`), `https` (`3600` y `3500`) e IIS Express (`3500` y `44360`); HTTPS requiere confiar el certificado local con `dotnet dev-certs https --trust`. Usa solo uno de los perfiles a la vez. La documentación (`/scalar-api`) solo se expone en `Development`; el contenedor usa `Production`.

Para detener la API sin eliminar la red externa ni el contenedor de Oracle:

```powershell
docker compose down
```

### Proxy inverso con nginx global

La API no publica ningún puerto. Las peticiones entran por el nginx global del repositorio [docker-containers](https://github.com/Loza64/docker-containers) (`proxy/nginx`), que la expone como `http://api-rbac.localhost` y la alcanza por la red externa `proxy_network`.

```text
Cliente → api-rbac.localhost:80 → some-nginx → net-api-rbac:3500 → some-oracle:1521
                                  (proxy_network)                 (oracle_network)
```

Antes de iniciar la API, levanta el nginx global, que crea la red `proxy_network` (`172.30.0.0/16`):

```powershell
cd ..\docker-containers\proxy\nginx
docker compose up -d
```

Para que la API use la IP real del cliente en el rate limit, `.env` debe confiar en esa red:

```text
FORWARDEDHEADERS__KNOWNNETWORKS__0=172.30.0.0/16
```

La configuración de esta API en el proxy está en `proxy/nginx/conf.d/api-rbac.conf` de ese repositorio: permite subidas de hasta 100 MB y espera hasta 120 s la respuesta, más que el timeout de subida a Cloudinary (90 s).

### Solución de problemas: `ORA-12154` al ejecutar en local

Si la API funciona en Docker pero con `dotnet run` falla con `ORA-12154`, revisa que el User Secret `ConnectionStrings:Default` use `localhost` (el host del contenedor Oracle solo se resuelve dentro de la red Docker).

## Producción

- Usa una clave JWT fuerte y única y credenciales del super admin fuera de los archivos versionados.
- Configura HTTPS, una instancia de Oracle administrada y políticas de copia de seguridad y acceso adecuadas.
- Revisa las migraciones antes de aplicarlas; fuera de Development el inicio no migra automáticamente salvo que `DATABASE__MIGRATEONSTARTUP=true`.
- La limitación de autenticación es por IP, por proceso y de ventana fija; no sustituye una política de rate limiting distribuida cuando se ejecutan varias instancias. Si la API corre detrás de un proxy o balanceador, configura `FORWARDEDHEADERS__KNOWNNETWORKS__0` (o `FORWARDEDHEADERS__KNOWNPROXIES__0`) con la red o IP del proxy; si no, todos los clientes comparten la IP del proxy y el límite de 10 peticiones por minuto se vuelve global. Nunca confíes en redes por las que llegue tráfico directo de internet, porque `X-Forwarded-For` se puede falsificar.

Configura las variables en el entorno de ejecución de la aplicación o en el gestor de secretos de la plataforma (por ejemplo, Azure App Service: **Configuración → Variables de entorno**; Docker/Kubernetes: configuración de entorno y Secrets del despliegue). Usa los nombres de .NET con `__` como separador y no guardes valores reales en el repositorio:

```text
ASPNETCORE_ENVIRONMENT=Production
CONNECTIONSTRINGS__DEFAULT=<connection string de Oracle>
JWT__ISSUER=<emisor del token>
JWT__AUDIENCE=<audiencia del token>
JWT__KEY=<clave aleatoria y secreta de al menos 32 caracteres>
SUPERADMIN__EMAIL=<correo del super admin>
SUPERADMIN__PASSWORD=<contraseña segura del super admin>
CORS__ALLOWEDORIGINS__0=https://app.example.com
CORS__ALLOWEDORIGINS__1=https://admin.example.com
```

Para CORS configura **una variable por dominio/origen** y usa índices consecutivos: `CORS__ALLOWEDORIGINS__0`, `CORS__ALLOWEDORIGINS__1`, `CORS__ALLOWEDORIGINS__2`, etc. Así puedes permitir varios dominios. Indica el origen exacto con esquema (`https://`) y puerto si aplica; no uses `*`. Después de guardar o cambiar las variables, reinicia la aplicación. La documentación (`/scalar-api`) solo se expone en `Development`, así que no está disponible en producción.