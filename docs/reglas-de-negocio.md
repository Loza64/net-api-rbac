# Reglas de negocio

## Autenticación y cuentas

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

## Roles y permisos

- Cada permiso se identifica por una clave, por ejemplo `users.read` o `roles.manage`. Los permisos conocidos se mantienen en el catálogo del código y se sincronizan con la base de datos al iniciar.
- `SUPER_ADMIN` es un rol reservado, activo y protegido. Recibe todos los permisos conocidos, incluidos los agregados al catálogo posteriormente. No se puede modificar ni eliminar y no se puede asignar desde la API.
- `ADMIN` y `USER` son roles base: se crean al iniciar y no pueden renombrarse ni eliminarse. `ADMIN` nace sin permisos y `USER` solo con `uploads.create`; esos permisos iniciales se asignan únicamente al crear el rol, así que los cambios del super admin se respetan. `USER` es el rol del registro público, así que no conviene asignarle permisos de administración; `ADMIN` puede recibir los permisos que el super admin decida.
- Los demás roles pueden crearse, activarse/desactivarse y recibir un conjunto completo de permisos mediante `PUT /api/roles/{id}/permissions`.
- No se puede eliminar un rol que tenga usuarios asignados. Tampoco se puede crear otro rol con el nombre reservado `SUPER_ADMIN`.
- La autorización de los endpoints protegidos consulta los permisos asociados al rol del usuario. Los permisos se almacenan en caché durante un máximo de dos minutos; los cambios de roles, permisos o usuarios invalidan esa caché.
- Todo endpoint exige por defecto una sesión válida de un usuario activo: sin bloqueo y con su rol activo. Esto incluye los que solo llevan `[Authorize]`, como el perfil, y los que no declaran ningún atributo. Los públicos lo indican con `[AllowAnonymous]`. Bloquear a un usuario o desactivar su rol le corta el acceso de inmediato, aunque su access token siga vigente.
- La caché de permisos y su invalidación viven en la memoria del proceso. Con una sola instancia de la API, los cambios aplican al instante; si se ejecutan varias instancias, las demás tardan hasta dos minutos en enterarse, hasta que la caché se lleve a un almacenamiento compartido como Redis.

## Jerarquía de roles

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

## Administración y persistencia

- Nadie modifica su propio usuario desde `/api/users` (responde `403`); los datos propios se cambian en `/api/auth/profile`.
- La cuenta super admin es intocable desde la administración: no se puede editar, bloquear, eliminar ni restaurar (responde `409`). Sus datos se cambian desde su perfil.
- El borrado de usuarios y roles es lógico: se registra `DeletedAt` y las consultas normales excluyen los registros eliminados.
- **Auditoría por usuario:** `USERS`, `ROLES` y `UPLOADS` guardan quién creó (`CREATED_BY_ID`), quién modificó por última vez (`UPDATED_BY_ID`) y quién borró (`DELETED_BY_ID`), con FK a `USERS.ID`. `AppDbContext` las llena solas al guardar, con el usuario del JWT (`ICurrentUser`); ningún servicio las asigna. Quedan en `NULL` cuando no hay sesión: registro público, seeder y jobs. Restaurar un registro limpia `DELETED_BY_ID`. Las actualizaciones masivas con `ExecuteUpdateAsync` (contador de intentos fallidos, revocación de tokens) no pasan por `SaveChanges` y no tocan estas columnas.
- Bloquear o eliminar un usuario revoca sus refresh tokens activos.
- Las respuestas de la API serializan las fechas en UTC con formato ISO 8601 y sufijo `Z`.
- Todos los errores se devuelven en JSON con el mismo formato. Ver [Formato de errores](#formato-de-errores).

## Formato de errores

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
| `503` | Base de datos no disponible (error transitorio) o servicio externo caído: circuito de Polly abierto o timeout | `DbException.IsTransient`, `RetryLimitExceededException`, `BrokenCircuitException`, `TimeoutRejectedException` |
| `504` | Tiempo de espera agotado | `TimeoutException` |

Los servicios de `Application` no devuelven códigos HTTP: lanzan `AppException` con un mensaje para el usuario y `GlobalExceptionHandler` la traduce. Los errores inesperados (500 y 503) se registran como error, los errores del cliente que no son `AppException` (413, 409 de base de datos) como advertencia, y las `AppException` no se registran porque son respuestas esperadas.

## Cuenta super admin

Al iniciar, el seeder garantiza que exista el rol `SUPER_ADMIN` con todos los permisos del catálogo y comprueba si hay **algún usuario con ese rol**:

- **Si no hay ninguno**, crea la cuenta con `SUPERADMIN__EMAIL`, `SUPERADMIN__PASSWORD`, `SUPERADMIN__USERNAME`, `SUPERADMIN__NAME` y `SUPERADMIN__SURNAME`. Si el email o el username ya los usa otra cuenta, el inicio falla con un mensaje que indica cuál cambiar.
- **Si ya existe**, no lo modifica. La configuración solo sirve para crearlo la primera vez; después, el super admin cambia su contraseña, usuario y email desde su perfil (`PATCH /api/auth/profile` y `PATCH /api/auth/profile/password`).

Por eso cambiar `SUPERADMIN__PASSWORD` o `SUPERADMIN__EMAIL` después del primer arranque no tiene efecto, y nunca se crea un segundo super admin aunque cambie el email configurado. Si pierdes el acceso a la cuenta, hay que recuperarla directamente en la base de datos: por ejemplo, quitándole el rol `SUPER_ADMIN` a esa cuenta para que el siguiente arranque cree una nueva con la configuración.

Los archivos y fotos de perfil están en [archivos.md](archivos.md).

[← Volver al README](../README.md)
