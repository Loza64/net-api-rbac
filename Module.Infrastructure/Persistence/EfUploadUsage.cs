using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Module.Application.Abstractions;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence;

public sealed class EfUploadUsage(AppDbContext db) : IUploadUsage
{
    private const int ChunkSize = 500;

    public async Task<IReadOnlySet<long>> FindInUseAsync(IReadOnlyCollection<long> uploadIds, CancellationToken ct)
    {
        var inUse = new HashSet<long>();
        if (uploadIds.Count == 0) return inUse;

        var sql = db.GetService<ISqlGenerationHelper>();
        var valueColumn = sql.DelimitIdentifier("Value");

        foreach (var (table, column) in GetReferences(sql))
        {
            foreach (var chunk in uploadIds.Distinct().Chunk(ChunkSize))
            {
                var placeholders = string.Join(", ", chunk.Select((_, index) => "{" + index + "}"));
                var query = "SELECT " + column + " AS " + valueColumn + " FROM " + table
                            + " WHERE " + column + " IN (" + placeholders + ")";
                var found = await db.Database
                    .SqlQueryRaw<long>(query, chunk.Cast<object>().ToArray())
                    .ToListAsync(ct);
                inUse.UnionWith(found);
            }
        }

        return inUse;
    }

    public async Task<IReadOnlyList<long>> FindOrphanIdsAsync(DateTime olderThanUtc, CancellationToken ct)
    {
        var sql = db.GetService<ISqlGenerationHelper>();
        var uploadType = db.Model.FindEntityType(typeof(Upload))
                         ?? throw new InvalidOperationException("Upload no está en el modelo.");
        var storeObject = StoreObjectIdentifier.Table(uploadType.GetTableName()!, uploadType.GetSchema());
        var idColumn = sql.DelimitIdentifier(uploadType.FindProperty(nameof(Upload.Id))!.GetColumnName(storeObject)!);
        var createdColumn = sql.DelimitIdentifier(uploadType.FindProperty(nameof(Upload.CreatedAt))!.GetColumnName(storeObject)!);
        var uploadsTable = sql.DelimitIdentifier(storeObject.Name, storeObject.Schema);

        var notReferenced = GetReferences(sql).Select(reference =>
            " AND NOT EXISTS (SELECT 1 FROM " + reference.Table + " r WHERE r." + reference.Column + " = u." + idColumn + ")");

        var query = "SELECT u." + idColumn + " AS " + sql.DelimitIdentifier("Value")
                    + " FROM " + uploadsTable + " u"
                    + " WHERE u." + createdColumn + " < {0}"
                    + string.Concat(notReferenced)
                    + " ORDER BY u." + idColumn;

        return await db.Database.SqlQueryRaw<long>(query, olderThanUtc).ToListAsync(ct);
    }

    private IEnumerable<(string Table, string Column)> GetReferences(ISqlGenerationHelper sql)
    {
        var uploadType = db.Model.FindEntityType(typeof(Upload))
                         ?? throw new InvalidOperationException("Upload no está en el modelo.");
        var relationalModel = db.Model.GetRelationalModel();
        var uploadsTable = relationalModel.FindTable(uploadType.GetTableName()!, uploadType.GetSchema());

        foreach (var table in relationalModel.Tables)
            foreach (var foreignKey in table.ForeignKeyConstraints)
            {
                if (foreignKey.PrincipalTable != uploadsTable) continue;
                foreach (var column in foreignKey.Columns)
                    yield return (sql.DelimitIdentifier(table.Name, table.Schema), sql.DelimitIdentifier(column.Name));
            }
    }
}
