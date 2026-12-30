# Archivos

![Librería de archivos](images/uploads.svg)

| Método | Ruta | Permiso |
|---|---|---|
| `POST` | `/api/uploads` · `/api/uploads/many` | `uploads.create` |
| `GET` | `/api/uploads` · `/api/uploads/{id}` | `uploads.read` |
| `DELETE` | `/api/uploads/{id}` | `uploads.delete` |
| `PUT` · `DELETE` | `/api/auth/profile/photo` | Sesión iniciada |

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
