# Despliegue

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

[← Volver al README](../README.md)
