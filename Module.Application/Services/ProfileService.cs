using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Profile;
using Module.Application.Contracts.Uploads;
using Module.Application.Contracts.Users;
using Module.Application.Mappings;
using Module.Domain.Constants;
using Module.Domain.Entities;

namespace Module.Application.Services;

public interface IProfileService
{
    Task<ProfileResponse> GetAsync(long userId, CancellationToken ct);
    Task<ProfileResponse> UpdateAsync(long userId, UpdateProfileRequest request, CancellationToken ct);
    Task<ProfileResponse> UpdatePhotoAsync(long userId, IdRequest request, CancellationToken ct);
    Task<ProfileResponse> RemovePhotoAsync(long userId, CancellationToken ct);
    Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct);
}

public class ProfileService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    IUploadService uploads) : IProfileService
{
    public async Task<ProfileResponse> GetAsync(long userId, CancellationToken ct) =>
        (await LoadAsync(userId, ct)).ToProfileResponse();

    public async Task<ProfileResponse> UpdateAsync(long userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);

        var username = request.Username?.Trim().ToLowerInvariant() ?? user.Username;
        var email = request.Email?.Trim().ToLowerInvariant() ?? user.Email;

        if (user.Role.Name == RoleNames.SuperAdmin && (username != user.Username || email != user.Email))
            throw AppException.Conflict("El usuario y el email del super admin se definen en las variables de entorno.");

        if (await db.Users.AnyAsync(u => u.Id != userId && u.Email == email, ct))
            throw AppException.Conflict("El email ya está en uso.");
        if (await db.Users.AnyAsync(u => u.Id != userId && u.Username == username, ct))
            throw AppException.Conflict("El nombre de usuario ya está en uso.");

        await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            if (request.Photo is not null)
                await AssignPhotoAsync(user, request.Photo.Id, transactionCt);

            user.Username = username;
            user.Email = email;
            user.Name = request.Name?.Trim() ?? user.Name;
            user.Surname = request.Surname?.Trim() ?? user.Surname;
        }, ct);

        return user.ToProfileResponse();
    }

    public async Task<ProfileResponse> UpdatePhotoAsync(long userId, IdRequest request, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);
        await unitOfWork.ExecuteInTransactionAsync(
            transactionCt => AssignPhotoAsync(user, request.Id, transactionCt), ct);
        return user.ToProfileResponse();
    }

    public async Task<ProfileResponse> RemovePhotoAsync(long userId, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);
        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            user.PhotoId = null;
            user.Photo = null;
            return Task.CompletedTask;
        }, ct);
        return user.ToProfileResponse();
    }

    public async Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);

        if (user.Role.Name == RoleNames.SuperAdmin)
            throw AppException.Conflict("La contraseña del super admin se define en la variable de entorno SuperAdmin__Password.");

        if (!hasher.Verify(request.CurrentPassword, user.Password))
            throw AppException.BadRequest("La contraseña actual es incorrecta.");

        if (request.NewPassword != request.ConfirmNewPassword)
            throw AppException.BadRequest("La confirmación de contraseña no coincide.");

        await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            user.Password = hasher.Hash(request.NewPassword);
            await db.RefreshTokens
                .Where(t => t.UserId == userId && !t.Revoked)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Revoked, true), transactionCt);
        }, ct);
    }

    private async Task AssignPhotoAsync(User user, long photoId, CancellationToken ct)
    {
        if (photoId == user.PhotoId) return;
        var photo = await uploads.GetForAttachAsync(
            photoId, new UploadAttachOptions(user.Id, UploadAttachOptions.Images), ct);
        user.PhotoId = photo.Id;
        user.Photo = photo;
    }

    private async Task<User> LoadAsync(long userId, CancellationToken ct)
    {
        var user = await db.Users
                       .Include(u => u.Role).ThenInclude(r => r.Permissions)
                       .Include(u => u.Photo)
                       .FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.NotFound("Usuario no encontrado.");
        if (user.Blocked) throw AppException.Forbidden("Usuario bloqueado.");
        return user;
    }
}
