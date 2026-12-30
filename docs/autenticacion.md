# Autenticación y permisos

## Sesión

![Sesión con access token y refresh token](images/session.svg)

## Cada petición

![Recorrido de una petición](images/request-flow.svg)

## Roles y jerarquía

| Rol | Nivel | Notas |
|---|---|---|
| `SUPER_ADMIN` | 100 | Todos los permisos; protegido; uno solo, creado al arrancar |
| `ADMIN` | 50 | Rol base; nace sin permisos |
| `USER` | 0 | Rol del registro público; nace con `uploads.create` |
| Personalizados | 0 a 99 | Se crean desde la API |

Los **permisos** dicen *qué* puedes hacer; el **nivel** dice *sobre quién*. Solo gestionas roles y usuarios de nivel inferior al tuyo, y no otorgas permisos que no tienes.

## Errores

Todas las respuestas de error tienen la misma forma:

```json
{ "status": 403, "message": "No tienes el permiso requerido: users.manage.", "traceId": "0HN8..." }
```

Tabla de códigos y reglas completas en [Reglas de negocio](reglas-de-negocio.md).

[← Volver al README](../README.md)
