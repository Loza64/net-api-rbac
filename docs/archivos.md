# Archivos

![Librería de archivos](images/uploads.svg)

| Método | Ruta | Permiso |
|---|---|---|
| `POST` | `/api/uploads` · `/api/uploads/many` | `uploads.create` |
| `GET` | `/api/uploads` · `/api/uploads/{id}` | `uploads.read` |
| `DELETE` | `/api/uploads/{id}` | `uploads.delete` |
| `PUT` · `DELETE` | `/api/auth/profile/photo` | Sesión iniciada |

## Resiliencia con Polly

Cada llamada a Cloudinary pasa por un pipeline de [Polly](https://www.pollydocs.org/) registrado con `AddResiliencePipeline` en `Resilience/PollyPipelines.cs`:

| Pipeline | Estrategias, en orden | Por qué |
|---|---|---|
| `cloudinary.upload` | Circuit breaker → timeout de 90 s | Sin reintentos: reintentar una subida podría duplicar el archivo |
| `cloudinary.destroy` | Reintentos (2, backoff exponencial con jitter) → circuit breaker → timeout de 8 s | Borrar es idempotente, así que reintentar es seguro |

- Los errores 4xx de Cloudinary y las cancelaciones no abren el circuito ni se reintentan (`Resilience/PollyFailures.cs`).
- Con el circuito abierto o tras un timeout, Polly lanza `BrokenCircuitException` o `TimeoutRejectedException`, y `GlobalExceptionHandler` responde `503`.
- `DestroyAsync` del SDK no acepta `CancellationToken`: se envuelve con `WaitAsync(token)` para que el timeout corte la espera.
- Polly escribe sus eventos (circuito abierto, timeout, reintento) en los logs y emite métricas para OpenTelemetry. `GET /api/health/polly` (permiso `system.read`) muestra si el circuito de cada pipeline está abierto o cerrado.
- Todo lo de Polly vive en `Resilience/`: `PollySettings` (sección `Polly`, variables `POLLY__*`), `PollyPipelines`, `PollyFailures` y `PollyCircuitStates`. Para proteger otro servicio externo, agrega su pipeline en `PollyPipelines`.

## Usar archivos en un módulo nuevo

1. **Relación en la entidad:** `public long? ImageId` + `public Upload? Image`, con `HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageId).OnDelete(DeleteBehavior.SetNull)`. Para varios archivos, una tabla intermedia con `Cascade`.
2. **El contrato recibe ids**, no archivos: `IdRequest? Image`.
3. **Valida el id antes de guardar:**

   ```csharp
   product.Image = await uploads.GetForAttachAsync(
       request.Image.Id,
       new UploadAttachOptions(ResourceTypes: UploadAttachOptions.Images),
       ct);
   product.ImageId = product.Image.Id;
   ```

4. **Al reemplazar o quitar un archivo, no lo borres:** si queda sin uso, el job lo limpia.

[← Volver al README](../README.md)
