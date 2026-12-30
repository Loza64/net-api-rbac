# Producción

- **Secretos** fuera del repositorio: variables de entorno o un gestor de secretos (AWS Secrets Manager, Azure Key Vault…). Clave JWT aleatoria de 32+ caracteres.
- **HTTPS**, Oracle administrado y copias de seguridad.
- **Migraciones:** fuera de `Development` solo se aplican con `DATABASE__MIGRATEONSTARTUP=true` o con `dotnet ef database update` en el despliegue.
- **Proxy o balanceador:** pon su red en `FORWARDEDHEADERS__KNOWNNETWORKS__0`; si no, todos los clientes comparten su IP en el rate limit. Nunca confíes en redes con tráfico directo de internet.
- **Varias instancias:** el rate limit y la caché de permisos viven en memoria, así que cada instancia cuenta por su lado.
- **CORS:** una variable por origen exacto (`CORS__ALLOWEDORIGINS__0`, `__1`…), nunca `*`.
- **Scalar** (`/scalar-api`) solo existe en `Development`.

Variables mínimas (`__` separa niveles):

```text
ASPNETCORE_ENVIRONMENT=Production
CONNECTIONSTRINGS__DEFAULT=<cadena de conexión de Oracle>
JWT__KEY=<clave aleatoria de al menos 32 caracteres>
SUPERADMIN__EMAIL=<correo del super admin>
SUPERADMIN__PASSWORD=<contraseña segura>
CLOUDINARY__CLOUDNAME=<cuenta>
CLOUDINARY__APIKEY=<api key>
CLOUDINARY__APISECRET=<api secret>
CORS__ALLOWEDORIGINS__0=https://app.example.com
FORWARDEDHEADERS__KNOWNNETWORKS__0=<red del proxy o balanceador>
```

El resto tiene valor en `Module.Api/appsettings.json`. Lista completa en [Configuración](configuracion.md).

[← Volver al README](../README.md)
