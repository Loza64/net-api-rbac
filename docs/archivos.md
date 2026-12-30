# Archivos y fotos de perfil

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

## Usar archivos en un módulo nuevo (productos, expedientes, categorías...)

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

[← Volver al README](../README.md)
