namespace Module.Application.Abstractions;

public interface IUploadUsage
{
    Task<IReadOnlySet<long>> FindInUseAsync(IReadOnlyCollection<long> uploadIds, CancellationToken ct);

    Task<IReadOnlyList<long>> FindOrphanIdsAsync(DateTime olderThanUtc, CancellationToken ct);
}
