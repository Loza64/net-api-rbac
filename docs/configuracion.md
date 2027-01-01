# Configuración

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

## Base de datos, JWT y super admin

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

## HTTP: CORS, proxy y cookie de sesión

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `CORS__ALLOWEDORIGINS__0` | `http://localhost:5173` | Origen permitido; agrega `__1`, `__2`... por cada frontend. Se exige al menos uno. |
| `FORWARDEDHEADERS__KNOWNNETWORKS__0` | `172.30.0.0/16` | Red de confianza (CIDR) cuyo `X-Forwarded-For` se acepta como IP real del cliente; en Docker, la de `proxy_network`. Se exige al menos una red o un proxy. |
| `FORWARDEDHEADERS__KNOWNPROXIES__0` | — | Alternativa: IP concreta de un proxy de confianza. Basta con definir redes o proxies. |
| `AUTH__REFRESHCOOKIE__NAME` | `rbac_refresh` | Nombre de la cookie del refresh token. |
| `AUTH__REFRESHCOOKIE__PATH` | `/api/auth` | Ruta a la que el navegador envía la cookie. |
| `AUTH__REFRESHCOOKIE__SECURE` | `true` | Exige HTTPS; los navegadores la aceptan también en `http://localhost` y `http://*.localhost`. |
| `AUTH__REFRESHCOOKIE__SAMESITE` | `Strict` | `Lax` o `None` (este último exige `Secure`) solo si el frontend vive en otro sitio. |

## Cloudinary

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `CLOUDINARY__CLOUDNAME` | El de tu cuenta | Credenciales de Cloudinary (panel → Settings → API Keys). |
| `CLOUDINARY__APIKEY` | El de tu cuenta | |
| `CLOUDINARY__APISECRET` | El de tu cuenta | Secreto. |
| `CLOUDINARY__FOLDER` | `net-web-api` | Carpeta donde se guardan los archivos. |

## Polly (resiliencia de las llamadas a Cloudinary)

Los nombres siguen las opciones de Polly: `CircuitBreaker*` configura `CircuitBreakerStrategyOptions`, `Timeout*` la estrategia de timeout y `Retry*` `RetryStrategyOptions`.

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `POLLY__CIRCUITBREAKERFAILURERATIO` | `0.5` | `FailureRatio`: proporción de fallos que abre el circuito (0.01 a 1). |
| `POLLY__CIRCUITBREAKERMINIMUMTHROUGHPUT` | `5` | `MinimumThroughput`: mínimo de llamadas en la ventana para poder abrirlo. |
| `POLLY__CIRCUITBREAKERSAMPLINGDURATIONMS` | `10000` | `SamplingDuration`: ventana en la que se cuentan los fallos. |
| `POLLY__CIRCUITBREAKERBREAKDURATIONMS` | `15000` | `BreakDuration`: tiempo que queda abierto antes de volver a probar. |
| `POLLY__TIMEOUTUPLOADMS` | `90000` | Timeout de cada subida; debe alcanzar para 100 MB. |
| `POLLY__TIMEOUTDESTROYMS` | `8000` | Timeout de cada intento de borrado. |
| `POLLY__RETRYDESTROYMAXATTEMPTS` | `2` | `MaxRetryAttempts` del borrado (0 a 5; 0 lo desactiva). Las subidas no se reintentan para no duplicar archivos. |
| `POLLY__RETRYDELAYMS` | `500` | `Delay`: espera antes del primer reintento; crece de forma exponencial, con jitter. |

## Jobs en segundo plano

| Variable | Valor recomendado | Descripción |
|---|---|---|
| `JOBS__ORPHANUPLOADSCLEANUP__ENABLED` | `true` | Activa la limpieza de uploads huérfanos. |
| `JOBS__ORPHANUPLOADSCLEANUP__CRON` | `*/15 * * * *` | Cada cuánto corre (cron, UTC). |
| `JOBS__ORPHANUPLOADSCLEANUP__MINAGEMINUTES` | `30` | Antigüedad mínima de un upload huérfano para borrarlo. |
| `JOBS__REFRESHTOKENSCLEANUP__ENABLED` | `true` | Activa la limpieza de refresh tokens de sesiones terminadas. |
| `JOBS__REFRESHTOKENSCLEANUP__CRON` | `17 3 * * *` | Una vez al día, 03:17 UTC. |

## Opcional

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

## Configurar User Secrets para desarrollo local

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

## CORS

Los orígenes permitidos se configuran mediante User Secrets en desarrollo local con la clave `Cors:AllowedOrigins`. Puedes autorizar **más de un dominio** añadiendo una entrada por índice:

```powershell
dotnet user-secrets set "Cors:AllowedOrigins:0" "https://app.example.com" --project .\Module.Api
dotnet user-secrets set "Cors:AllowedOrigins:1" "https://admin.example.com" --project .\Module.Api
```

Para permitir un tercer dominio, agrega `Cors:AllowedOrigins:2` y continúa con índices consecutivos. Usa el origen exacto, incluyendo esquema y puerto cuando aplique. Para producción, configura la misma lista en el gestor de configuración/secretos del entorno desplegado. No se habilitan credenciales de navegador ni se permite cualquier origen.

[← Volver al README](../README.md)
