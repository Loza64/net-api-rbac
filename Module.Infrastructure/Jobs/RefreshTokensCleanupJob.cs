using Cronos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Module.Application.Abstractions;

namespace Module.Infrastructure.Jobs;

public sealed class RefreshTokensCleanupJob(
    IServiceScopeFactory scopeFactory,
    IOptions<RefreshTokensCleanupSettings> options,
    TimeProvider timeProvider,
    ILogger<RefreshTokensCleanupJob> logger) : BackgroundService
{
    private const string JobName = "refresh-tokens-cleanup";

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
                await RunOnceAsync(stoppingToken);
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

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var deleted = await db.RefreshTokens
            .Where(t => !db.RefreshTokens.Any(live =>
                live.FamilyId == t.FamilyId && !live.Used && !live.Revoked && live.ExpiresAt > now))
            .ExecuteDeleteAsync(ct);

        if (deleted > 0)
            logger.LogInformation("Limpieza de refresh tokens: {Deleted} borrados", deleted);

        return deleted;
    }
}
