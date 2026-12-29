using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Permissions;
using Module.Application.Mappings;

namespace Module.Application.Services;

public class PermissionCatalogService(IApplicationDbContext db, IUnitOfWork unitOfWork) : IPermissionCatalogService
{
    public async Task<PagedResult<PermissionDto>> ListAsync(PermissionListQuery q, CancellationToken ct)
    {
        var query = db.Permissions.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.TrimLower();
            query = query.Where(p => p.Name.ToLower().Contains(s) || p.Title.ToLower().Contains(s));
        }

        var sort = SortOrder.Parse(q.Sort, "name");
        var ordered = sort.Is("title")
            ? (sort.Descending ? query.OrderByDescending(p => p.Title) : query.OrderBy(p => p.Title))
            : (sort.Descending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name));

        return await ordered
            .Select(p => new PermissionDto(p.Id, p.Name, p.Title))
            .ToPagedAsync(q.Page, q.PageSize, ct);
    }

    public async Task<PermissionDto> GetAsync(long id, CancellationToken ct)
    {
        var permission = await db.Permissions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                         ?? throw AppException.NotFound("Permiso no encontrado.");
        return permission.ToDto();
    }

    public async Task<PermissionDto> UpdateAsync(long id, string title, CancellationToken ct)
    {
        var permission = await db.Permissions.FirstOrDefaultAsync(p => p.Id == id, ct)
                         ?? throw AppException.NotFound("Permiso no encontrado.");
        permission.Title = title.Trim();
        await unitOfWork.SaveChangesAsync(ct);
        return permission.ToDto();
    }
}
