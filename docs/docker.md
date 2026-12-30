# Docker y nginx

> **Antes de dockerizar la API, levanta el nginx global** del repo [docker-containers](https://github.com/Loza64/docker-containers). La API usa las redes `proxy_network` y `oracle_network` como externas: Docker no las crea por ella, y si no existen `docker compose up` falla.

![Cómo enruta el nginx global](images/nginx.svg)

| URL | Qué sirve |
|---|---|
| http://api-rbac.localhost | La API (nginx → `net-api-rbac:3500`) |
| http://react-dashboard.localhost | El [dashboard](https://github.com/Loza64/react-dashboard-app); sus llamadas a `/api/*` van a la API por el mismo origen |

## Levantar todo

Con los tres repos en la misma carpeta:

```powershell
# 1. Oracle: crea oracle_network
cd ..\docker-containers\database\oracle;  docker compose up -d

# 2. nginx: crea proxy_network y publica el puerto 80
cd ..\..\proxy\nginx;  docker compose up -d

# 3. API
cd ..\..\..\net-api-rbac;  docker compose up -d --build
```

La primera vez, crea el `.env` con `Copy-Item .env.example .env` y completa los secretos. No lo repitas después: sobrescribe tu `.env`.

## Imagen publicada

El CI publica la imagen en [Docker Hub](https://hub.docker.com/r/loza64/net-api-rbac) cuando los tests pasan:

| Tag | Cuándo |
|---|---|
| `latest` | Cada push a `main` y cada versión |
| `sha-<commit>` | Cada push a `main` |
| `1.2.0` · `1.2` | Al crear el tag de git `v1.2.0` |

La imagen no trae secretos: el contenedor no arranca hasta que le pases los de tu `.env`.

```powershell
docker run -p 3500:3500 --env-file .env loza64/net-api-rbac:latest
```

## Comandos útiles

| Tarea | Comando |
|---|---|
| Ver logs | `docker compose logs -f app` |
| Validar `compose.yaml` y `.env` | `docker compose config -q` |
| Reconstruir tras cambiar código o `.env` | `docker compose up -d --build` |
| Detener (sin tocar Oracle ni nginx) | `docker compose down` |

## A tener en cuenta

- La API **no publica puertos**: solo nginx la alcanza, por `proxy_network`.
- En `.env`, el host de Oracle es `some-oracle`. Con `dotnet run`, fuera de Docker, es `localhost` (si no, `ORA-12154`).
- `FORWARDEDHEADERS__KNOWNNETWORKS__0=172.30.0.0/16` es la red del nginx: así el rate limit ve la IP real del cliente.
- nginx acepta subidas de hasta 100 MB y espera 120 s, más que el timeout de Cloudinary (90 s).

[← Volver al README](../README.md)
