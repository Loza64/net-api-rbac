using Cronos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Module.Application.Services;

namespace Module.Infrastructure.Jobs;

public sealed class OrphanUploadsCleanupJob(
    IServiceScopeFactory scopeFactory,
    IOptions<OrphanUploadsCleanupSettings> options,
    TimeProvider timeProvider,
    ILogger<OrphanUploadsCleanupJob> logger) : BackgroundService
{
    private const string JobName = "orphan-uploads-cleanup";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Job \"{Job}\" deshabilitado por configuración", JobName);
            return;
        }

        if (!CronExpression.TryParse(settings.Cron, out var cron))
            throw new InvalidOperationException($"Expresión cron inválida para el job \"{JobName}\": \"{settings.Cron}\"");

        logger.LogInformation("Job \"{Job}\" iniciado (cron: \"{Cron}\")", JobName, settings.Cron);

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var next = cron.GetNextOccurrence(now);
            if (next is null) return;

            try
            {
                await Task.Delay(next.Value - now, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await RunOnceAsync(settings.MinAgeMinutes, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Job \"{Job}\" falló de forma inesperada", JobName);
            }
        }
    }

    public async Task RunOnceAsync(int minAgeMinutes, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var uploads = scope.ServiceProvider.GetRequiredService<IUploadService>();

        var olderThan = timeProvider.GetUtcNow().UtcDateTime.AddMinutes(-minAgeMinutes);
        var orphanIds = await uploads.FindOrphanIdsAsync(olderThan, ct);
        if (orphanIds.Count == 0) return;

        logger.LogInformation(
            "Limpieza de uploads huérfanos: {Count} candidato(s) sin usuario asociado (id: {Ids})",
            orphanIds.Count, string.Join(", ", orphanIds));

        var deleted = 0;
        var failed = 0;
        foreach (var id in orphanIds)
        {
            try
            {
                await uploads.DeleteAsync(id, ct);
                deleted++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                logger.LogError(ex, "No se pudo limpiar el upload huérfano {Id}", id);
            }
        }

        logger.LogInformation(
            "Limpieza de uploads huérfanos: {Scanned} escaneados, {Deleted} borrados, {Failed} fallidos",
            orphanIds.Count, deleted, failed);
    }
}
